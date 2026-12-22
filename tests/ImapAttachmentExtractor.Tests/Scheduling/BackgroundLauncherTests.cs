using ImapAttachmentExtractor.Background;

namespace ImapAttachmentExtractor.Tests.Scheduling;

public sealed class BackgroundLauncherTests
{
    [Fact]
    public void CreateStartInfo_RunsInstalledConsoleApplicationWithoutConsoleWindow()
    {
        var executable = Path.Combine(Path.GetTempPath(), "application with spaces", "ImapAttachmentExtractor.exe");

        var startInfo = BackgroundLauncher.CreateStartInfo(executable);

        Assert.Equal(executable, startInfo.FileName);
        Assert.Equal(Path.GetDirectoryName(executable), startInfo.WorkingDirectory);
        Assert.Equal(new[] { "run" }, startInfo.ArgumentList);
        Assert.False(startInfo.UseShellExecute);
        Assert.True(startInfo.CreateNoWindow);
        Assert.True(startInfo.RedirectStandardOutput);
        Assert.True(startInfo.RedirectStandardError);
    }
}
