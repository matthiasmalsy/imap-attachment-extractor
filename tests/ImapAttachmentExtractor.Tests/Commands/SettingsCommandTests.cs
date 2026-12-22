using ImapAttachmentExtractor.Commands;
using ImapAttachmentExtractor.Configuration;

namespace ImapAttachmentExtractor.Tests.Commands;

public sealed class SettingsCommandTests
{
    [Fact]
    public void SetDebugAndExtensions_PersistSettingsAndNormalizeExtensions()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            AppConfigurationStore.Save(path, new AppConfiguration(
                "imap.example.com", 993, ImapSecurityMode.SslOnConnect, "user", "INBOX",
                @"C:\output", @"C:\data"));
            var command = new SettingsCommand(path);

            command.SetDebug(true);
            command.SetExtensions(".PDF, xml, P7M");

            var configuration = AppConfigurationStore.Load(path);
            Assert.True(configuration.LogDebug);
            Assert.Equal("pdf,xml,p7m", configuration.AllowedExtensions);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("pdf,,xml")]
    [InlineData("pdf,../exe")]
    [InlineData("pdf,*")]
    public void SetExtensions_RejectsInvalidListsWithoutChangingConfiguration(string extensions)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            AppConfigurationStore.Save(path, new AppConfiguration(
                "imap.example.com", 993, ImapSecurityMode.SslOnConnect, "user", "INBOX",
                @"C:\output", @"C:\data"));

            Assert.Throws<InvalidDataException>(() => new SettingsCommand(path).SetExtensions(extensions));
            Assert.Equal("pdf,xml,p7m", AppConfigurationStore.Load(path).AllowedExtensions);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
