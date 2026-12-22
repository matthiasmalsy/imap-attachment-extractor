using System.Text;
using ImapAttachmentExtractor.Export;
using ImapAttachmentExtractor.Mail;
using ImapAttachmentExtractor.Storage;
using Microsoft.Data.Sqlite;

namespace ImapAttachmentExtractor.Tests.Export;

public sealed class AttachmentExporterTests
{
    [Fact]
    public async Task ProcessAsync_SavesLongFilenameAtWindowsComponentLimit()
    {
        using var directory = new TemporaryDirectory();
        var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "output")).FullName;
        using var stateStore = new ProcessingStateStore(Path.Combine(directory.Path, "state.sqlite"));
        var attachment = CreateAttachment("1", "1", new string('a', 250) + ".pdf", _ => Bytes("invoice"));

        var result = await new AttachmentExporter(stateStore).ProcessAsync(
            One(attachment), outputDirectory, CancellationToken.None, "pdf");

        Assert.Equal(1, result.SavedCount);
        Assert.Single(Directory.GetFiles(outputDirectory));
    }

    [Fact]
    public async Task ProcessAsync_FiltersExtensionsAndUsesSenderDomain()
    {
        using var directory = new TemporaryDirectory();
        var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "output")).FullName;
        using var stateStore = new ProcessingStateStore(Path.Combine(directory.Path, "state.sqlite"));
        var exporter = new AttachmentExporter(stateStore);
        var pdf = CreateAttachment("1", "1", "invoice.PDF", _ => Bytes("invoice")) with
        {
            SenderDomain = "example.com"
        };
        var text = CreateAttachment("2", "1", "notes.txt", _ => Bytes("notes"));
        var actions = new List<string>();

        var result = await exporter.ProcessAsync(
            Many(pdf, text), outputDirectory, CancellationToken.None, "pdf,xml,p7m",
            (attachment, action, _) =>
            {
                actions.Add($"{attachment.FileName}:{action}");
                return Task.CompletedTask;
            });

        Assert.Equal(1, result.SavedCount);
        Assert.Single(Directory.GetFiles(outputDirectory), path => path.Contains("_example.com_invoice.PDF", StringComparison.Ordinal));
        Assert.Contains("invoice.PDF:saved", actions);
        Assert.Contains("notes.txt:filtered", actions);
        Assert.Null(await stateStore.GetAsync("2", "1", CancellationToken.None));
    }

    [Fact]
    public async Task ExportAsync_DoesNotMarkFailedWriteComplete()
    {
        using var directory = new TemporaryDirectory();
        var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "output")).FullName;
        using var stateStore = new ProcessingStateStore(Path.Combine(directory.Path, "state.sqlite"));
        var exporter = new AttachmentExporter(stateStore);
        var attachment = CreateAttachment(
            "message-1",
            "part-1",
            "invoice.pdf",
            _ => Task.FromException<Stream>(new IOException("read failed")));

        var result = await exporter.ProcessAsync(One(attachment), outputDirectory, CancellationToken.None);

        Assert.Equal(1, result.FailedCount);
        Assert.Empty(Directory.GetFiles(outputDirectory));
        Assert.Equal(
            ProcessingStatus.Pending,
            (await stateStore.GetAsync("message-1", "part-1", CancellationToken.None))?.Status);
    }

    [Fact]
    public async Task ExportAsync_TreatsInvalidAttachmentContentAsRecoverableFailure()
    {
        using var directory = new TemporaryDirectory();
        var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "output")).FullName;
        using var stateStore = new ProcessingStateStore(Path.Combine(directory.Path, "state.sqlite"));
        var exporter = new AttachmentExporter(stateStore);
        var attachment = CreateAttachment(
            "123:456",
            "0.0",
            "broken.pdf",
            _ => Task.FromException<Stream>(
                new InvalidDataException("simulated missing attachment content")));

        var result = await exporter.ProcessAsync(One(attachment), outputDirectory, CancellationToken.None);

        Assert.Equal(1, result.FailedCount);
        Assert.Contains("simulated missing attachment content", result.Failures[0].Error);
        Assert.Empty(Directory.GetFiles(outputDirectory));
    }

    [Fact]
    public async Task ExportAsync_RecoversPendingFileAfterStateUpdateFailure()
    {
        using var directory = new TemporaryDirectory();
        var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "output")).FullName;
        var databasePath = Path.Combine(directory.Path, "state.sqlite");
        using var stateStore = new ProcessingStateStore(databasePath);
        var exporter = new AttachmentExporter(stateStore);
        var attachment = CreateAttachment("message-1", "part-1", "invoice.pdf", _ => Bytes("same content"));

        await using (var connection = new SqliteConnection($"Data Source={databasePath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TRIGGER fail_completion
                BEFORE UPDATE OF status ON processed_attachments
                BEGIN
                    SELECT RAISE(FAIL, 'simulated completion failure');
                END;
                """;
            await command.ExecuteNonQueryAsync();
        }

        var firstRun = await exporter.ProcessAsync(One(attachment), outputDirectory, CancellationToken.None);

        Assert.Equal(1, firstRun.FailedCount);
        Assert.Single(Directory.GetFiles(outputDirectory, "*.pdf"));
        Assert.Equal(
            ProcessingStatus.Pending,
            (await stateStore.GetAsync("message-1", "part-1", CancellationToken.None))?.Status);

        await using (var connection = new SqliteConnection($"Data Source={databasePath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "DROP TRIGGER fail_completion;";
            await command.ExecuteNonQueryAsync();
        }

        var retry = await exporter.ProcessAsync(One(attachment), outputDirectory, CancellationToken.None);

        Assert.Equal(1, retry.SavedCount);
        Assert.Equal(0, retry.FailedCount);
        Assert.Single(Directory.GetFiles(outputDirectory, "*.pdf"));
        Assert.Equal(
            ProcessingStatus.Completed,
            (await stateStore.GetAsync("message-1", "part-1", CancellationToken.None))?.Status);
    }

    [Fact]
    public async Task ExportAsync_DoesNotOverwriteCollision()
    {
        using var directory = new TemporaryDirectory();
        var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "output")).FullName;
        using var stateStore = new ProcessingStateStore(Path.Combine(directory.Path, "state.sqlite"));
        var exporter = new AttachmentExporter(stateStore);
        var receivedAt = new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero);
        var attachments = Many(
            CreateAttachment("message-1", "part-1", "invoice.pdf", _ => Bytes("first"), receivedAt),
            CreateAttachment("message-2", "part-1", "invoice.pdf", _ => Bytes("second"), receivedAt));

        var result = await exporter.ProcessAsync(attachments, outputDirectory, CancellationToken.None);

        var files = Directory.GetFiles(outputDirectory, "*.pdf").OrderBy(path => path, StringComparer.Ordinal).ToArray();
        Assert.Equal(2, result.SavedCount);
        Assert.Equal(2, files.Length);
        Assert.Equal(
            new[] { "first", "second" },
            files.Select(path => Encoding.UTF8.GetString(File.ReadAllBytes(path))).OrderBy(content => content, StringComparer.Ordinal));
        Assert.Contains(
            files,
            path => Path.GetFileName(path).EndsWith("invoice (1).pdf", StringComparison.Ordinal));
    }

    private static MailAttachment CreateAttachment(
        string messageId,
        string partId,
        string fileName,
        Func<CancellationToken, Task<Stream>> openContent,
        DateTimeOffset? receivedAt = null) =>
        new(messageId, partId, receivedAt ?? new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero), fileName, openContent);

    private static Task<Stream> Bytes(string text) =>
        Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(text), writable: false));

    private static async IAsyncEnumerable<MailAttachment> One(MailAttachment attachment)
    {
        yield return attachment;
        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<MailAttachment> Many(params MailAttachment[] attachments)
    {
        foreach (var attachment in attachments)
        {
            yield return attachment;
        }

        await Task.CompletedTask;
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
