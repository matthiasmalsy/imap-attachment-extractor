using System.Text.Json;
using ImapAttachmentExtractor.Configuration;

namespace ImapAttachmentExtractor.Tests.Configuration;

public sealed class AppConfigurationStoreTests
{
    [Fact]
    public void SaveThenLoad_PreservesConfiguredValues()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        var expected = new AppConfiguration(
            "imap.example.com",
            993,
            ImapSecurityMode.SslOnConnect,
            "invoices@example.com",
            "INBOX/Invoices",
            @"C:\Users\Tester\OneDrive\Invoices",
            @"C:\Users\Tester\AppData\Local\ImapAttachmentExtractor");

        AppConfigurationStore.Save(path, expected);

        Assert.Equal(expected, AppConfigurationStore.Load(path));
    }

    [Fact]
    public void Load_MissingFile_ThrowsFileNotFoundException()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "missing.json");

        Assert.Throws<FileNotFoundException>(() => AppConfigurationStore.Load(path));
    }

    [Fact]
    public void Load_MalformedJson_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(path, "{ malformed");

        Assert.Throws<InvalidDataException>(() => AppConfigurationStore.Load(path));
    }

    [Fact]
    public void Load_EmptyRequiredPath_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new AppConfiguration(
            "imap.example.com",
            993,
            ImapSecurityMode.SslOnConnect,
            "invoices@example.com",
            "INBOX/Invoices",
            "",
            @"C:\Users\Tester\AppData\Local\ImapAttachmentExtractor")));

        Assert.Throws<InvalidDataException>(() => AppConfigurationStore.Load(path));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void Save_InvalidPort_ThrowsInvalidDataException(int port)
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        var configuration = new AppConfiguration(
            "imap.example.com",
            port,
            ImapSecurityMode.SslOnConnect,
            "invoices@example.com",
            "INBOX",
            @"C:\Users\Tester\OneDrive\Invoices",
            @"C:\Users\Tester\AppData\Local\ImapAttachmentExtractor");

        Assert.Throws<InvalidDataException>(() => AppConfigurationStore.Save(path, configuration));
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
