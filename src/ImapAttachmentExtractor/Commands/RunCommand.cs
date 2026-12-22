using System.Security.Cryptography;
using System.Text.Json;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using ImapAttachmentExtractor.Authentication;
using ImapAttachmentExtractor.Configuration;
using ImapAttachmentExtractor.Export;
using ImapAttachmentExtractor.Imap;
using ImapAttachmentExtractor.Logging;
using ImapAttachmentExtractor.Mail;
using ImapAttachmentExtractor.Storage;
using Microsoft.Data.Sqlite;
using MailKit.Net.Imap;
using MailKit.Security;

namespace ImapAttachmentExtractor.Commands;

public sealed class RunCommand
{
    private readonly string _configurationPath;
    private readonly IImapAttachmentReaderFactory _readerFactory;
    private readonly TextWriter _output;

    public RunCommand(
        string configurationPath,
        IImapAttachmentReaderFactory readerFactory,
        TextWriter output)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configurationPath);
        _configurationPath = Path.GetFullPath(configurationPath);
        _readerFactory = readerFactory ?? throw new ArgumentNullException(nameof(readerFactory));
        _output = output ?? throw new ArgumentNullException(nameof(output));
    }

    // A named Mutex must be released by the thread that acquired it.
    public Task<int> ExecuteAsync(CancellationToken cancellationToken) =>
        Task.Run(() => ExecuteUnderMutex(cancellationToken), cancellationToken);

    private int ExecuteUnderMutex(CancellationToken cancellationToken)
    {
        using var mutex = new Mutex(initiallyOwned: false, $"Local\\ImapAttachmentExtractor-{Environment.UserName}");
        var ownsMutex = false;
        try
        {
            try
            {
                ownsMutex = mutex.WaitOne(TimeSpan.Zero);
            }
            catch (AbandonedMutexException)
            {
                ownsMutex = true;
            }

            if (!ownsMutex)
            {
                _output.WriteLine("Another ImapAttachmentExtractor run is already in progress; this run was skipped.");
                return 0;
            }

            return ExecuteCoreAsync(cancellationToken).GetAwaiter().GetResult();
        }
        catch (Exception exception) when (IsOperationalException(exception, cancellationToken))
        {
            _output.WriteLine($"Run failed: {exception.Message}");
            return 1;
        }
        finally
        {
            if (ownsMutex)
            {
                mutex.ReleaseMutex();
            }
        }
    }

    private async Task<int> ExecuteCoreAsync(CancellationToken cancellationToken)
    {
        RunLogger? logger = null;
        try
        {
            var configuration = AppConfigurationStore.Load(_configurationPath);
            if (string.IsNullOrWhiteSpace(configuration.ImapHost))
            {
                throw new InvalidOperationException(
                    "This configuration is not an IMAP configuration. Run setup again.");
            }

            logger = new RunLogger(configuration.DataDirectory, DateTimeOffset.Now);
            var password = await ImapCredentialStore.LoadAsync(
                configuration.DataDirectory,
                cancellationToken);
            using var reader = await _readerFactory.CreateAsync(
                configuration,
                password,
                cancellationToken);
            using var stateStore = new ProcessingStateStore(
                Path.Combine(configuration.DataDirectory, "processing.sqlite"));
            var exporter = new AttachmentExporter(stateStore);
            var allowedExtensions = SettingsCommand.NormalizeExtensions(configuration.AllowedExtensions);
            var summary = await exporter.ProcessAsync(
                ReadAttachmentsAsync(reader, configuration.MailboxFolder, configuration.LogDebug, logger, cancellationToken),
                configuration.OutputDirectory,
                cancellationToken,
                allowedExtensions,
                configuration.LogDebug
                    ? (attachment, action, token) => logger.LogAsync(
                        $"Mail {SafeLogValue(attachment.MessageId)} attachment {SafeLogValue(attachment.FileName)}: {action}", token)
                    : null);

            foreach (var failure in summary.Failures)
            {
                var message = $"Failed message '{failure.MessageId}', part '{failure.PartId}': {failure.Error}";
                await logger.LogAsync(message, cancellationToken);
                _output.WriteLine(message);
            }

            var resultMessage =
                $"Run completed: saved {summary.SavedCount}, skipped {summary.SkippedCount}, failed {summary.FailedCount}.";
            await logger.LogAsync(resultMessage, cancellationToken);
            _output.WriteLine(resultMessage);
            return summary.FailedCount == 0 ? 0 : 1;
        }
        catch (Exception exception) when (IsOperationalException(exception, cancellationToken))
        {
            var message = $"Run failed: {exception.Message}";
            if (logger is not null)
            {
                await logger.LogAsync(message, CancellationToken.None);
            }

            _output.WriteLine(message);
            return 1;
        }
    }

    private static async IAsyncEnumerable<MailAttachment> ReadAttachmentsAsync(
        IImapAttachmentReader reader,
        string folderName,
        bool debug,
        RunLogger logger,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var message in reader.ReadFolderMessagesAsync(folderName, cancellationToken))
        {
            if (debug)
            {
                await logger.LogAsync(
                    $"Mail read {message.SentAt:O} from={SafeLogValue(message.Sender)} subject={SafeLogValue(message.Subject)} id={SafeLogValue(message.MessageId)}",
                    cancellationToken);
                if (message.Attachments.Count == 0)
                {
                    await logger.LogAsync($"Mail {SafeLogValue(message.MessageId)}: skipped (no attachments)", cancellationToken);
                }
            }

            foreach (var attachment in message.Attachments)
            {
                yield return attachment;
            }
        }
    }

    private static string SafeLogValue(string value) =>
        string.Concat(value.Select(character => char.IsControl(character) ? ' ' : character));

    private static bool IsOperationalException(Exception exception, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && !cancellationToken.IsCancellationRequested
            || exception is IOException
            or UnauthorizedAccessException
            or InvalidOperationException
            or InvalidDataException
            or JsonException
            or HttpRequestException
            or SocketException
            or AuthenticationException
            or ImapProtocolException
            or ImapCommandException
            or CryptographicException
            or SqliteException;
}
