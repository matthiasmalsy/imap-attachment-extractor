#if VERIFY_WINDOWS_TASKS
using System.Diagnostics;
using System.Xml;
using System.Xml.Linq;
using System.Text;
using ImapAttachmentExtractor.Scheduling;

namespace ImapAttachmentExtractor.Tests.Scheduling;

public sealed class WindowsTaskSystemTests
{
    [Fact]
    public async Task InstallAsync_RegistersAndRemovesDisabledTaskUsingCurrentUser()
    {
        var executable = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.exe");
        await File.WriteAllTextAsync(executable, string.Empty);
        var runner = new TemporaryTaskRunner();
        try
        {
            await new WindowsTaskInstaller(runner).InstallAsync(executable, CancellationToken.None);
            Assert.True(runner.Registered);
        }
        finally
        {
            if (runner.Registered)
            {
                var deletion = await runner.ExecuteAsync(["/Delete", "/TN", runner.Name, "/F"], CancellationToken.None);
                Assert.True(deletion.ExitCode == 0, deletion.StandardError);
            }

            File.Delete(executable);
        }
    }

    private sealed class TemporaryTaskRunner : IProcessRunner
    {
        public string Name { get; } = $"ImapAttachmentExtractor-Verification-{Guid.NewGuid():N}";
        public bool Registered { get; private set; }

        public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            var xmlPath = arguments[Array.IndexOf(arguments.ToArray(), "/XML") + 1];
            var xml = XDocument.Load(xmlPath);
            XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            xml.Descendants(ns + "Settings").Single().Element(ns + "Enabled")!.Value = "false";
            using (var writer = XmlWriter.Create(xmlPath, new XmlWriterSettings { Encoding = Encoding.Unicode }))
            {
                xml.Save(writer);
            }

            var result = await ExecuteAsync(["/Create", "/TN", Name, "/XML", xmlPath], cancellationToken);
            Registered = result.ExitCode == 0;
            return result;
        }

        public async Task<ProcessResult> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            var startInfo = new ProcessStartInfo("schtasks.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo)!;
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return new ProcessResult(process.ExitCode, await output, await error);
        }
    }
}
#endif
