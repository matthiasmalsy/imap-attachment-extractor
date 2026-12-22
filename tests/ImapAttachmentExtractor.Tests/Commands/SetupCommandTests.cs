using ImapAttachmentExtractor.Commands;
using ImapAttachmentExtractor.Configuration;
using ImapAttachmentExtractor.Imap;
using ImapAttachmentExtractor.Mail;

namespace ImapAttachmentExtractor.Tests.Commands;

public sealed class SetupCommandTests
{
    [Fact]
    public async Task ExecuteAsync_PreservesExistingDebugAndExtensionSettings()
    {
        using var directory = new TemporaryDirectory();
        var dataDirectory = Path.Combine(directory.Path, "data");
        var outputDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "output")).FullName;
        var configPath = Path.Combine(directory.Path, "config.json");
        AppConfigurationStore.Save(configPath, new AppConfiguration(
            "old.example.com", 993, ImapSecurityMode.SslOnConnect, "user", "INBOX",
            outputDirectory, dataDirectory) { LogDebug = true, AllowedExtensions = "pdf,txt" });
        using var input = new StringReader(string.Join(Environment.NewLine,
            "imap.example.com", "993", "1", "user", "password", outputDirectory, "INBOX"));
        var command = new SetupCommand(input, new StringWriter(), new SuccessfulImapReaderFactory(), configPath, dataDirectory);

        var exitCode = await command.ExecuteAsync(CancellationToken.None);

        Assert.Equal(0, exitCode);
        var configuration = AppConfigurationStore.Load(configPath);
        Assert.True(configuration.LogDebug);
        Assert.Equal("pdf,txt", configuration.AllowedExtensions);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsMissingImapHostBeforeFactoryCall()
    {
        using var directory = new TemporaryDirectory();
        using var input = new StringReader(
            Environment.NewLine +
            "993" + Environment.NewLine +
            "1" + Environment.NewLine +
            "invoices@example.com" + Environment.NewLine +
            "app-password" + Environment.NewLine +
            @"C:\Users\Tester\OneDrive\Invoices" + Environment.NewLine);
        using var output = new StringWriter();
        var factory = new FakeImapReaderFactory();
        var command = new SetupCommand(
            input,
            output,
            factory,
            Path.Combine(directory.Path, "config.json"),
            Path.Combine(directory.Path, "data"));

        var exitCode = await command.ExecuteAsync(CancellationToken.None);

        Assert.NotEqual(0, exitCode);
        Assert.Contains("host", output.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(Path.Combine(directory.Path, "config.json")));
        Assert.False(factory.WasCalled);
    }

    [Fact]
    public async Task ExecuteAsync_ReportsImapConnectionFailure()
    {
        using var directory = new TemporaryDirectory();
        using var input = new StringReader(
            "imap.example.com" + Environment.NewLine +
            "993" + Environment.NewLine +
            "1" + Environment.NewLine +
            "invoices@example.com" + Environment.NewLine +
            "app-password" + Environment.NewLine +
            @"C:\Users\Tester\OneDrive\Invoices" + Environment.NewLine);
        using var output = new StringWriter();
        var command = new SetupCommand(
            input,
            output,
            new FailingImapReaderFactory(),
            Path.Combine(directory.Path, "config.json"),
            Path.Combine(directory.Path, "data"));

        var exitCode = await command.ExecuteAsync(CancellationToken.None);

        Assert.NotEqual(0, exitCode);
        Assert.Contains("Setup failed:", output.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(directory.Path, "config.json")));
    }

    [Fact]
    public async Task ExecuteAsync_RejectsMalformedPort()
    {
        using var directory = new TemporaryDirectory();
        using var input = new StringReader(
            "imap.example.com" + Environment.NewLine +
            "abc" + Environment.NewLine);
        using var output = new StringWriter();
        var command = new SetupCommand(
            input,
            output,
            new FailingImapReaderFactory(),
            Path.Combine(directory.Path, "config.json"),
            Path.Combine(directory.Path, "data"));

        var exitCode = await command.ExecuteAsync(CancellationToken.None);

        Assert.NotEqual(0, exitCode);
        Assert.Contains("port", output.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(Path.Combine(directory.Path, "config.json")));
    }

    private sealed class FakeImapReaderFactory : IImapAttachmentReaderFactory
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

    private sealed class FailingImapReaderFactory : IImapAttachmentReaderFactory
    {
        public Task<IImapAttachmentReader> CreateAsync(
            AppConfiguration configuration,
            string password,
            CancellationToken cancellationToken) =>
            Task.FromException<IImapAttachmentReader>(
                new IOException("simulated IMAP connection failure"));
    }

    private sealed class SuccessfulImapReaderFactory : IImapAttachmentReaderFactory
    {
        public Task<IImapAttachmentReader> CreateAsync(
            AppConfiguration configuration, string password, CancellationToken cancellationToken) =>
            Task.FromResult<IImapAttachmentReader>(new SuccessfulImapReader());
    }

    private sealed class SuccessfulImapReader : IImapAttachmentReader
    {
        public Task<IReadOnlyList<string>> ListFoldersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(["INBOX"]);

        public Task OpenFolderAsync(string folderName, CancellationToken cancellationToken) => Task.CompletedTask;

        public IAsyncEnumerable<MailMessage> ReadFolderMessagesAsync(string folderName, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<MailAttachment> ReadFolderAttachmentsAsync(string folderName, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Dispose() { }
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
