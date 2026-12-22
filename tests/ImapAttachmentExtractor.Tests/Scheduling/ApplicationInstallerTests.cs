using ImapAttachmentExtractor.Scheduling;

namespace ImapAttachmentExtractor.Tests.Scheduling;

public sealed class ApplicationInstallerTests
{
    [Fact]
    public void Install_CopiesApplicationWithoutTouchingUserData()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
        var data = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
        try
        {
            File.WriteAllText(Path.Combine(source, "ImapAttachmentExtractor.exe"), "console");
            File.WriteAllText(Path.Combine(source, "ImapAttachmentExtractor.Background.exe"), "background");
            File.WriteAllText(Path.Combine(source, "HOWTO.md"), "instructions");
            File.WriteAllText(Path.Combine(data, "config.json"), "existing configuration");

            var background = new ApplicationInstaller(data).Install(source);

            Assert.Equal(Path.Combine(data, "app", "ImapAttachmentExtractor.Background.exe"), background);
            Assert.Equal("background", File.ReadAllText(background));
            Assert.Equal("console", File.ReadAllText(Path.Combine(data, "app", "ImapAttachmentExtractor.exe")));
            Assert.Equal("instructions", File.ReadAllText(Path.Combine(data, "app", "HOWTO.md")));
            Assert.Equal("existing configuration", File.ReadAllText(Path.Combine(data, "config.json")));
            Assert.Equal(background, new ApplicationInstaller(data).Install(Path.Combine(data, "app")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Install_RejectsIncompleteDistributionBeforeCopying()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
        var data = Path.Combine(root, "data");
        try
        {
            File.WriteAllText(Path.Combine(source, "ImapAttachmentExtractor.exe"), "console");

            Assert.Throws<FileNotFoundException>(() => new ApplicationInstaller(data).Install(source));
            Assert.False(Directory.Exists(Path.Combine(data, "app")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
