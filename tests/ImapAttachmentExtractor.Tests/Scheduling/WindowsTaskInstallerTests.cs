using ImapAttachmentExtractor.Scheduling;

namespace ImapAttachmentExtractor.Tests.Scheduling;

public sealed class WindowsTaskInstallerTests
{
    [Fact]
    public async Task InstallAsync_RegistersQuotedExecutableForLogonAndFifteenMinuteRuns()
    {
        using var directory = new TemporaryDirectory();
        var executablePath = Path.Combine(directory.Path, "Gmail Adapter.exe");
        await File.WriteAllTextAsync(executablePath, string.Empty);
        var runner = new FakeProcessRunner();
        var installer = new WindowsTaskInstaller(runner, @"TEST\CurrentUser");

        await installer.InstallAsync(executablePath, CancellationToken.None);

        Assert.Equal(2, runner.Invocations.Count);
        Assert.All(runner.Invocations, invocation => Assert.Equal("schtasks.exe", invocation.FileName));
        Assert.Equal(
            new[]
            {
                "/Create", "/TN", WindowsTaskInstaller.LogonTaskName,
                "/TR", $"\"{Path.GetFullPath(executablePath)}\" run",
                "/RU", @"TEST\CurrentUser", "/SC", "ONLOGON", "/F", "/IT"
            },
            runner.Invocations[0].Arguments);
        Assert.Equal(
            new[]
            {
                "/Create", "/TN", WindowsTaskInstaller.IntervalTaskName,
                "/TR", $"\"{Path.GetFullPath(executablePath)}\" run",
                "/RU", @"TEST\CurrentUser", "/SC", "MINUTE", "/MO", "15", "/F", "/IT"
            },
            runner.Invocations[1].Arguments);
    }

    [Fact]
    public async Task RemoveAsync_DeletesOnlyTheTwoOwnedTasks()
    {
        var runner = new FakeProcessRunner();
        var installer = new WindowsTaskInstaller(runner);

        await installer.RemoveAsync(CancellationToken.None);

        Assert.Equal(2, runner.Invocations.Count);
        Assert.All(runner.Invocations, invocation => Assert.Equal("schtasks.exe", invocation.FileName));
        Assert.Equal(
            new[] { "/Delete", "/TN", WindowsTaskInstaller.LogonTaskName, "/F" },
            runner.Invocations[0].Arguments);
        Assert.Equal(
            new[] { "/Delete", "/TN", WindowsTaskInstaller.IntervalTaskName, "/F" },
            runner.Invocations[1].Arguments);
    }

    private sealed class FakeProcessRunner : IProcessRunner
    {
        public List<ProcessInvocation> Invocations { get; } = [];

        public Task<ProcessResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            CancellationToken cancellationToken)
        {
            Invocations.Add(new ProcessInvocation(fileName, arguments.ToArray()));
            return Task.FromResult(new ProcessResult(0, string.Empty, string.Empty));
        }
    }

    private sealed record ProcessInvocation(string FileName, IReadOnlyList<string> Arguments);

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
