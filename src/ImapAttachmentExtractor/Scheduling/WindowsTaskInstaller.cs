namespace ImapAttachmentExtractor.Scheduling;

public sealed class WindowsTaskInstaller
{
    public const string LogonTaskName = "ImapAttachmentExtractor-AtLogon";
    public const string IntervalTaskName = "ImapAttachmentExtractor-Every15Minutes";

    private readonly IProcessRunner _processRunner;
    private readonly string _runAsUser;

    public WindowsTaskInstaller(IProcessRunner processRunner, string? runAsUser = null)
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _runAsUser = runAsUser ?? System.Security.Principal.WindowsIdentity.GetCurrent().Name;
        if (string.IsNullOrWhiteSpace(_runAsUser))
        {
            throw new InvalidOperationException("The current Windows user identity could not be determined.");
        }
    }

    public async Task InstallAsync(string executablePath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        var fullExecutablePath = Path.GetFullPath(executablePath);
        if (!File.Exists(fullExecutablePath))
        {
            throw new FileNotFoundException("The ImapAttachmentExtractor executable was not found.", fullExecutablePath);
        }

        var taskCommand = $"\"{fullExecutablePath}\" run";
        await RunAndEnsureSuccessAsync(
            [
                "/Create", "/TN", LogonTaskName,
                "/TR", taskCommand,
                "/RU", _runAsUser,
                "/SC", "ONLOGON", "/F", "/IT"
            ],
            cancellationToken);
        await RunAndEnsureSuccessAsync(
            [
                "/Create", "/TN", IntervalTaskName,
                "/TR", taskCommand,
                "/RU", _runAsUser,
                "/SC", "MINUTE", "/MO", "15", "/F", "/IT"
            ],
            cancellationToken);
    }

    public async Task RemoveAsync(CancellationToken cancellationToken)
    {
        await RunAndEnsureSuccessAsync(
            ["/Delete", "/TN", LogonTaskName, "/F"],
            cancellationToken);
        await RunAndEnsureSuccessAsync(
            ["/Delete", "/TN", IntervalTaskName, "/F"],
            cancellationToken);
    }

    private async Task RunAndEnsureSuccessAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var result = await _processRunner.RunAsync("schtasks.exe", arguments, cancellationToken);
        if (result.ExitCode != 0)
        {
            var details = string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardOutput
                : result.StandardError;
            throw new IOException(
                $"schtasks.exe failed with exit code {result.ExitCode}: {details}".TrimEnd());
        }
    }
}
