using ImapAttachmentExtractor.Configuration;

namespace ImapAttachmentExtractor.Commands;

public sealed class SettingsCommand(string configurationPath)
{
    public void SetDebug(bool enabled)
    {
        var configuration = AppConfigurationStore.Load(configurationPath);
        AppConfigurationStore.Save(configurationPath, configuration with { LogDebug = enabled });
    }

    public void SetExtensions(string extensions)
    {
        var normalized = NormalizeExtensions(extensions);
        var configuration = AppConfigurationStore.Load(configurationPath);
        AppConfigurationStore.Save(configurationPath, configuration with { AllowedExtensions = normalized });
    }

    public static string NormalizeExtensions(string extensions)
    {
        if (string.IsNullOrWhiteSpace(extensions))
        {
            throw new InvalidDataException("At least one file extension is required.");
        }

        var values = extensions.Split(',').Select(value => value.Trim().TrimStart('.').ToLowerInvariant()).ToArray();
        if (values.Any(value => value.Length == 0 || value.Any(character => !char.IsAsciiLetterOrDigit(character))))
        {
            throw new InvalidDataException("File extensions must contain only letters or digits.");
        }

        return string.Join(',', values.Distinct(StringComparer.Ordinal));
    }
}
