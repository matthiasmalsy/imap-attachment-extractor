using ImapAttachmentExtractor.Commands;
using ImapAttachmentExtractor.Configuration;
using ImapAttachmentExtractor.Imap;

namespace ImapAttachmentExtractor.Tests.Commands;

public sealed class SetupCommandTests
{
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
