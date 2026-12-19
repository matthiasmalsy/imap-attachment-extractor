using System.Text;
using System.Text.Json;

namespace ImapAttachmentExtractor.Configuration;

public static class AppConfigurationStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    public static AppConfiguration Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The ImapAttachmentExtractor configuration file was not found.", path);
        }

        AppConfiguration? configuration;
        try
        {
            configuration = JsonSerializer.Deserialize<AppConfiguration>(File.ReadAllText(path), SerializerOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The ImapAttachmentExtractor configuration file contains invalid JSON.", exception);
        }

        if (configuration is null)
        {
            throw new InvalidDataException("The ImapAttachmentExtractor configuration file is empty.");
        }

        Validate(configuration);
        return configuration;
    }

    public static void Save(string path, AppConfiguration configuration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(configuration);
        Validate(configuration);

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temporaryPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";

        try
        {
            var json = JsonSerializer.Serialize(configuration, SerializerOptions);
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static void Validate(AppConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration.ImapHost))
        {
            throw new InvalidDataException("The IMAP host is required.");
        }

        if (configuration.ImapPort is < 1 or > 65535)
        {
            throw new InvalidDataException("The IMAP port must be between 1 and 65535.");
        }

        if (!Enum.IsDefined(configuration.SecurityMode))
        {
            throw new InvalidDataException("The IMAP security mode is invalid.");
        }

        if (string.IsNullOrWhiteSpace(configuration.Username))
        {
            throw new InvalidDataException("The IMAP username is required.");
        }

        if (string.IsNullOrWhiteSpace(configuration.MailboxFolder))
        {
            throw new InvalidDataException("The IMAP mailbox folder is required.");
        }

        if (string.IsNullOrWhiteSpace(configuration.OutputDirectory))
        {
            throw new InvalidDataException("The OneDrive output directory is required.");
        }

        if (string.IsNullOrWhiteSpace(configuration.DataDirectory))
        {
            throw new InvalidDataException("The local data directory is required.");
        }
    }
}
