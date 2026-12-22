using System.ComponentModel;
using ImapAttachmentExtractor.Background;

var executablePath = Path.Combine(AppContext.BaseDirectory, "ImapAttachmentExtractor.exe");
try
{
    var result = await BackgroundLauncher.RunAsync(executablePath);
    if (result.ExitCode != 0)
    {
        await LogFailureAsync($"Extractor exited with code {result.ExitCode}.{Environment.NewLine}{result.Output}{result.Error}");
    }

    return result.ExitCode;
}
catch (Exception exception) when (
    exception is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
{
    await LogFailureAsync($"Could not run extractor: {exception.Message}");
    return 1;
}

static async Task LogFailureAsync(string message)
{
    var directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ImapAttachmentExtractor", "logs");
    Directory.CreateDirectory(directory);
    await File.AppendAllTextAsync(
        Path.Combine(directory, "background-errors.log"),
        $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
}
