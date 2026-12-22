using System.Security.Cryptography;
using ImapAttachmentExtractor.Files;
using ImapAttachmentExtractor.Mail;
using ImapAttachmentExtractor.Storage;
using Microsoft.Data.Sqlite;

namespace ImapAttachmentExtractor.Export;

public sealed record ExportFailure(string MessageId, string PartId, string Error);

public sealed record ExportRunSummary(
    int SavedCount,
    int SkippedCount,
    IReadOnlyList<ExportFailure> Failures)
{
    public int FailedCount => Failures.Count;
}

public sealed class AttachmentExporter
{
    private readonly ProcessingStateStore _stateStore;

    public AttachmentExporter(ProcessingStateStore stateStore)
    {
        _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
    }


    public async Task<ExportRunSummary> ProcessAsync(
        IAsyncEnumerable<MailAttachment> attachments,
        string outputDirectory,
        CancellationToken cancellationToken,
        string? allowedExtensions = null,
        Func<MailAttachment, string, CancellationToken, Task>? onAction = null)
    {
        ArgumentNullException.ThrowIfNull(attachments);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        if (!Directory.Exists(outputDirectory))
        {
            throw new DirectoryNotFoundException($"OneDrive output directory '{outputDirectory}' does not exist.");
        }

        var savedCount = 0;
        var skippedCount = 0;
        var failures = new List<ExportFailure>();
        var extensions = allowedExtensions?.Split(',').ToHashSet(StringComparer.OrdinalIgnoreCase);

        await foreach (var attachment in attachments.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (extensions is not null && !extensions.Contains(Path.GetExtension(attachment.FileName).TrimStart('.')))
            {
                if (onAction is not null)
                {
                    await onAction(attachment, "filtered", cancellationToken);
                }

                continue;
            }

            string? temporaryPath = null;
            var action = "failed";
            try
            {
                var record = await _stateStore.GetAsync(
                    attachment.MessageId,
                    attachment.PartId,
                    cancellationToken);

                if (record?.Status == ProcessingStatus.Completed)
                {
                    skippedCount++;
                    action = "skipped";
                }
                else if (record?.Status == ProcessingStatus.Pending && File.Exists(record.OutputPath))
                {
                    if (await ContentMatchesAsync(attachment, record.OutputPath, cancellationToken))
                    {
                        await _stateStore.MarkCompletedAsync(
                            attachment.MessageId,
                            attachment.PartId,
                            cancellationToken);
                        savedCount++;
                        action = "saved";
                    }
                    else
                    {
                        failures.Add(new ExportFailure(
                            attachment.MessageId,
                            attachment.PartId,
                            $"Reserved output path '{record.OutputPath}' exists with different content."));
                    }
                }
                else
                {
                    record ??= await ReserveOutputPathAsync(attachment, outputDirectory, cancellationToken);
                    temporaryPath = Path.Combine(
                        outputDirectory,
                        $".imap-attachment-{Guid.NewGuid():N}.tmp");

                    await WriteTemporaryFileAsync(attachment, temporaryPath, cancellationToken);
                    File.Move(temporaryPath, record.OutputPath, overwrite: false);
                    temporaryPath = null;
                    await _stateStore.MarkCompletedAsync(
                        attachment.MessageId,
                        attachment.PartId,
                        cancellationToken);
                    savedCount++;
                    action = "saved";
                }
            }
            catch (Exception exception) when (IsRecoverable(exception))
            {
                failures.Add(new ExportFailure(attachment.MessageId, attachment.PartId, exception.Message));
            }
            finally
            {
                if (temporaryPath is not null)
                {
                    DeleteTemporaryFile(temporaryPath, attachment, failures);
                }
            }

            if (onAction is not null)
            {
                await onAction(attachment, action, cancellationToken);
            }
        }

        return new ExportRunSummary(savedCount, skippedCount, failures);
    }

    private async Task<ProcessingRecord> ReserveOutputPathAsync(
        MailAttachment attachment,
        string outputDirectory,
        CancellationToken cancellationToken)
    {
        var existing = await _stateStore.GetAsync(attachment.MessageId, attachment.PartId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        for (var collisionIndex = 0; ; collisionIndex++)
        {
            var fileName = AttachmentFileNameFactory.CreateName(
                attachment.ReceivedAt,
                attachment.FileName,
                TimeZoneInfo.Local,
                collisionIndex,
                attachment.SenderDomain);
            var outputPath = Path.GetFullPath(Path.Combine(outputDirectory, fileName));
            if (File.Exists(outputPath))
            {
                continue;
            }

            if (await _stateStore.TryReserveAsync(
                attachment.MessageId,
                attachment.PartId,
                outputPath,
                cancellationToken))
            {
                return new ProcessingRecord(outputPath, ProcessingStatus.Pending);
            }

            existing = await _stateStore.GetAsync(attachment.MessageId, attachment.PartId, cancellationToken);
            if (existing is not null)
            {
                return existing;
            }
        }
    }

    private static async Task WriteTemporaryFileAsync(
        MailAttachment attachment,
        string temporaryPath,
        CancellationToken cancellationToken)
    {
        await using var source = await attachment.OpenContentAsync(cancellationToken);
        await using var destination = new FileStream(
            temporaryPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            FileOptions.Asynchronous);
        await source.CopyToAsync(destination, cancellationToken);
        await destination.FlushAsync(cancellationToken);
    }

    private static async Task<bool> ContentMatchesAsync(
        MailAttachment attachment,
        string outputPath,
        CancellationToken cancellationToken)
    {
        await using var source = await attachment.OpenContentAsync(cancellationToken);
        await using var existingFile = new FileStream(
            outputPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var sourceHash = await SHA256.HashDataAsync(source, cancellationToken);
        var existingHash = await SHA256.HashDataAsync(existingFile, cancellationToken);
        return CryptographicOperations.FixedTimeEquals(sourceHash, existingHash);
    }

    private static bool IsRecoverable(Exception exception) =>
        exception is IOException
            or UnauthorizedAccessException
            or SqliteException
            or InvalidDataException
            or CryptographicException;

    private static void DeleteTemporaryFile(
        string temporaryPath,
        MailAttachment attachment,
        ICollection<ExportFailure> failures)
    {
        if (!File.Exists(temporaryPath))
        {
            return;
        }

        try
        {
            File.Delete(temporaryPath);
        }
        catch (IOException exception)
        {
            failures.Add(new ExportFailure(
                attachment.MessageId,
                attachment.PartId,
                $"Could not remove temporary file '{temporaryPath}': {exception.Message}"));
        }
        catch (UnauthorizedAccessException exception)
        {
            failures.Add(new ExportFailure(
                attachment.MessageId,
                attachment.PartId,
                $"Could not remove temporary file '{temporaryPath}': {exception.Message}"));
        }
    }
}
