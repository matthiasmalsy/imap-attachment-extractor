using System.Diagnostics;

namespace ImapAttachmentExtractor.Background;

public static class BackgroundLauncher
{
    public static ProcessStartInfo CreateStartInfo(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        var startInfo = new ProcessStartInfo(executablePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(executablePath))!,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("run");
        return startInfo;
    }

    public static async Task<(int ExitCode, string Output, string Error)> RunAsync(string executablePath)
    {
        using var process = Process.Start(CreateStartInfo(executablePath))
            ?? throw new InvalidOperationException("The extractor process could not be started.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output, await error);
    }
}
