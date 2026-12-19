namespace ImapAttachmentExtractor.Cli;

public enum AppCommand
{
    Setup,
    Run,
    InstallTask,
    RemoveTask
}

public static class CommandLineParser
{
    public static bool TryParse(string[] args, out AppCommand command)
    {
        command = default;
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
