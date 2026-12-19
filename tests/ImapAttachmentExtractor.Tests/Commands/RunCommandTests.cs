using ImapAttachmentExtractor.Authentication;
using ImapAttachmentExtractor.Commands;
using ImapAttachmentExtractor.Configuration;
using ImapAttachmentExtractor.Imap;
using ImapAttachmentExtractor.Mail;

namespace ImapAttachmentExtractor.Tests.Commands;

public sealed class RunCommandTests
{
    [Fact]
    public async Task ExecuteAsync_ReturnsNonzeroWhenImapCredentialIsMissing()
    {
        using var directory = new TemporaryDirectory();
        var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "output")).FullName;
        var dataDirectory = Path.Combine(directory.Path, "data");
        var configPath = Path.Combine(directory.Path, "config.json");
        AppConfigurationStore.Save(
            configPath,
            new AppConfiguration(
                "imap.example.com",
                993,
                ImapSecurityMode.SslOnConnect,
                "invoices@example.com",
                "INBOX",
                outputDirectory,
                dataDirectory));
        var factory = new MissingCredentialImapReaderFactory();
        var command = new RunCommand(configPath, factory, new StringWriter());

        var exitCode = await command.ExecuteAsync(CancellationToken.None);

        Assert.NotEqual(0, exitCode);
        Assert.False(factory.WasCalled);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsNonzeroAndLogsWhenAttachmentFails()
    {
        using var directory = new TemporaryDirectory();
        var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "output")).FullName;
        var dataDirectory = Path.Combine(directory.Path, "data");
        var configPath = Path.Combine(directory.Path, "config.json");
        AppConfigurationStore.Save(
            configPath,
            new AppConfiguration(
                "imap.example.com",
                993,
                ImapSecurityMode.SslOnConnect,
                "invoices@example.com",
                "INBOX",
                outputDirectory,
                dataDirectory));
        await ImapCredentialStore.SaveAsync(
            dataDirectory,
            "app-password",
            CancellationToken.None);
        var output = new StringWriter();
        var command = new RunCommand(
            configPath,
            new FailingAttachmentReaderFactory(),
            output);

        var exitCode = await command.ExecuteAsync(CancellationToken.None);

        Assert.NotEqual(0, exitCode);
        Assert.Contains("simulated attachment read failure", output.ToString(), StringComparison.Ordinal);
        var logFiles = Directory.GetFiles(Path.Combine(dataDirectory, "logs"), "*.log");
        Assert.Single(logFiles);
        Assert.Contains(
            "simulated attachment read failure",
            await File.ReadAllTextAsync(logFiles[0]),
            StringComparison.Ordinal);
    }

    private sealed class MissingCredentialImapReaderFactory : IImapAttachmentReaderFactory
    {
        public bool WasCalled { get; private set; }

        public Task<IImapAttachmentReader> CreateAsync(
            AppConfiguration configuration,
            string password,
            CancellationToken cancellationToken)
        {
            WasCalled = true;
            throw new NotImplementedException();
        }
    }

    private sealed class FailingAttachmentReaderFactory : IImapAttachmentReaderFactory
    {
        public Task<IImapAttachmentReader> CreateAsync(
            AppConfiguration configuration,
            string password,
            CancellationToken cancellationToken) =>
            Task.FromResult<IImapAttachmentReader>(new FailingAttachmentReader());
    }

    private sealed class FailingAttachmentReader : IImapAttachmentReader
    {
        public Task<IReadOnlyList<string>> ListFoldersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(["INBOX"]);

        public Task OpenFolderAsync(string folderName, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public async IAsyncEnumerable<MailAttachment> ReadFolderAttachmentsAsync(
            string folderName,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            yield return new MailAttachment(
                "123:456",
                "0.0",
                new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero),
                "invoice.pdf",
                _ => Task.FromException<Stream>(new IOException("simulated attachment read failure")));
            await Task.CompletedTask;
        }

        public void Dispose()
        {
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
