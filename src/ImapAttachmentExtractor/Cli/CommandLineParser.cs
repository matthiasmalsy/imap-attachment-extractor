namespace ImapAttachmentExtractor.Cli;

public enum AppCommand
{
    Setup,
    Run,
    InstallTask,
    RemoveTask,
    LogDebug,
    Extensions
}

public static class CommandLineParser
{
    public static bool TryParse(string[] args, out AppCommand command) =>
        TryParse(args, out command, out _);

    public static bool TryParse(string[] args, out AppCommand command, out string? argument)
    {
        command = default;
        argument = null;
        if (args.Length == 2)
        {
            if (args[0].Equals("logdebug", StringComparison.OrdinalIgnoreCase) &&
                (args[1].Equals("on", StringComparison.OrdinalIgnoreCase) ||
                 args[1].Equals("off", StringComparison.OrdinalIgnoreCase)))
            {
                command = AppCommand.LogDebug;
                argument = args[1];
                return true;
            }

            if (args[0].Equals("extensions", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(args[1]))
            {
                command = AppCommand.Extensions;
                argument = args[1];
                return true;
            }
        }

        if (args.Length != 1)
        {
            return false;
        }

        switch (args[0].ToLowerInvariant())
        {
            case "setup":
                command = AppCommand.Setup;
                return true;
            case "run":
                command = AppCommand.Run;
                return true;
            case "install-task":
                command = AppCommand.InstallTask;
                return true;
            case "remove-task":
                command = AppCommand.RemoveTask;
                return true;
            default:
                return false;
        }
    }
}
