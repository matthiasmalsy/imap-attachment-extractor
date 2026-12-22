using System.Xml.Linq;
using System.Globalization;
using ImapAttachmentExtractor.Scheduling;

namespace ImapAttachmentExtractor.Tests.Scheduling;

public sealed class WindowsTaskInstallerTests
{
    [Fact]
    public async Task InstallAsync_UsesGregorianDateRegardlessOfCurrentCulture()
    {
        var executable = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.exe");
        await File.WriteAllTextAsync(executable, string.Empty);
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
            var runner = new FakeProcessRunner();
            await new WindowsTaskInstaller(runner, "S-1-5-21-1-2-3-1001")
                .InstallAsync(executable, CancellationToken.None);

            XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            var start = runner.TaskXml!.Descendants(ns + "StartBoundary").Single().Value;
            Assert.StartsWith(DateTime.Now.Year.ToString(CultureInfo.InvariantCulture), start, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            File.Delete(executable);
        }
    }

    [Fact]
    public async Task InstallAsync_RegistersInteractiveTaskForSpecificUserWithLogonAndRepetition()
    {
        var executable = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.exe");
        await File.WriteAllTextAsync(executable, string.Empty);
        try
        {
            var runner = new FakeProcessRunner();
            var installer = new WindowsTaskInstaller(runner, "S-1-5-21-1-2-3-1001");

            await installer.InstallAsync(executable, CancellationToken.None);

            Assert.Equal("schtasks.exe", runner.FileName);
            Assert.Contains("ImapAttachmentExtractor-S-1-5-21-1-2-3-1001", runner.Arguments);
            XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            var task = Assert.IsType<XDocument>(runner.TaskXml);
            Assert.Equal("S-1-5-21-1-2-3-1001", task.Descendants(ns + "Principal").Single().Element(ns + "UserId")?.Value);
            Assert.Equal("S-1-5-21-1-2-3-1001", task.Descendants(ns + "LogonTrigger").Single().Element(ns + "UserId")?.Value);
            Assert.Equal("InteractiveToken", task.Descendants(ns + "LogonType").Single().Value);
            Assert.Equal("LeastPrivilege", task.Descendants(ns + "RunLevel").Single().Value);
            Assert.Equal("PT15M", task.Descendants(ns + "Interval").Single().Value);
            Assert.Equal(Path.GetFullPath(executable), task.Descendants(ns + "Command").Single().Value);
        }
        finally
        {
            File.Delete(executable);
        }
    }

    [Fact]
    public async Task RemoveAsync_DeletesOnlyCurrentUsersTask()
    {
        var runner = new FakeProcessRunner();
        var installer = new WindowsTaskInstaller(runner, "S-1-5-21-1-2-3-1001");

        await installer.RemoveAsync(CancellationToken.None);

        Assert.Equal(new[] { "/Delete", "/TN", "ImapAttachmentExtractor-S-1-5-21-1-2-3-1001", "/F" }, runner.Arguments);
    }

    private sealed class FakeProcessRunner : IProcessRunner
    {
        public string? FileName { get; private set; }
        public IReadOnlyList<string> Arguments { get; private set; } = [];
        public XDocument? TaskXml { get; private set; }

        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            FileName = fileName;
            Arguments = arguments.ToArray();
            var xmlIndex = Array.IndexOf(Arguments.ToArray(), "/XML");
            if (xmlIndex >= 0)
            {
                TaskXml = XDocument.Load(Arguments[xmlIndex + 1]);
            }

            return Task.FromResult(new ProcessResult(0, string.Empty, string.Empty));
        }
    }
}
