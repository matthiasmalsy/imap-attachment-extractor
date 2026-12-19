using ImapAttachmentExtractor.Cli;
using ImapAttachmentExtractor.Commands;
using ImapAttachmentExtractor.Imap;
using ImapAttachmentExtractor.Scheduling;

if (!CommandLineParser.TryParse(args, out var command))
{
    Console.Error.WriteLine("Usage: ImapAttachmentExtractor <setup|run|install-task|remove-task>");
    return 2;
}

var dataDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "ImapAttachmentExtractor");
var configurationPath = Path.Combine(dataDirectory, "config.json");
var readerFactory = new ImapAttachmentReaderFactory();

try
{
    switch (command)
    {
        case AppCommand.Setup:
            return await new SetupCommand(
                Console.In,
                Console.Out,
                readerFactory,
                configurationPath,
                dataDirectory).ExecuteAsync(CancellationToken.None);
        case AppCommand.Run:
            return await new RunCommand(
                configurationPath,
                readerFactory,
                Console.Out).ExecuteAsync(CancellationToken.None);
        case AppCommand.InstallTask:
            var executablePath = Environment.ProcessPath
                ?? throw new InvalidOperationException("The current executable path could not be determined.");
            await new WindowsTaskInstaller(new ProcessRunner())
                .InstallAsync(executablePath, CancellationToken.None);
            Console.WriteLine("ImapAttachmentExtractor scheduled tasks were installed.");
            return 0;
        case AppCommand.RemoveTask:
            await new WindowsTaskInstaller(new ProcessRunner())
                .RemoveAsync(CancellationToken.None);
            Console.WriteLine("ImapAttachmentExtractor scheduled tasks were removed.");
            return 0;
        default:
            Console.Error.WriteLine($"Unsupported command '{command}'.");
            return 2;
    }
}
catch (Exception exception) when (
    exception is IOException
        or UnauthorizedAccessException
        or InvalidOperationException
        or System.ComponentModel.Win32Exception)
{
    Console.Error.WriteLine($"Command failed: {exception.Message}");
    return 1;
}
