using System.Globalization;
using System.Text;

namespace ImapAttachmentExtractor.Logging;

public sealed class RunLogger
{
    private readonly string _logPath;

    public RunLogger(string dataDirectory, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        var logDirectory = Path.Combine(dataDirectory, "logs");
        Directory.CreateDirectory(logDirectory);
        _logPath = Path.Combine(logDirectory, $"{now:yyyy-MM-dd}.log");
    }

    public Task LogAsync(string message, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        var line = $"{DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)} {message}{Environment.NewLine}";
        return File.AppendAllTextAsync(_logPath, line, new UTF8Encoding(false), cancellationToken);
    }
}
