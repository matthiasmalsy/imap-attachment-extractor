namespace ImapAttachmentExtractor.Scheduling;

public sealed class ApplicationInstaller(string dataDirectory)
{
    private static readonly string[] Files =
    [
        "ImapAttachmentExtractor.exe",
        "ImapAttachmentExtractor.Background.exe",
        "HOWTO.md"
    ];

    public string Install(string sourceDirectory)
    {
        var source = Path.GetFullPath(sourceDirectory);
        var destination = Path.GetFullPath(Path.Combine(dataDirectory, "app"));
        foreach (var name in Files)
        {
            var path = Path.Combine(source, name);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"The installation file '{name}' was not found.", path);
            }
        }

        Directory.CreateDirectory(destination);
        foreach (var name in Files)
        {
            var sourcePath = Path.Combine(source, name);
            var destinationPath = Path.Combine(destination, name);
            if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var temporaryPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.Copy(sourcePath, temporaryPath);
                File.Move(temporaryPath, destinationPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }

        return Path.Combine(destination, "ImapAttachmentExtractor.Background.exe");
    }
}
