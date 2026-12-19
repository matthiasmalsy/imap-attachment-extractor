using System.Globalization;
using System.Text;

namespace ImapAttachmentExtractor.Files;

public static class AttachmentFileNameFactory
{
    private const int MaximumComponentLength = 255;

    public static string CreateName(
        DateTimeOffset receivedAt,
        string originalFileName,
        TimeZoneInfo timeZone,
        int collisionIndex = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentNullException.ThrowIfNull(timeZone);
        ArgumentOutOfRangeException.ThrowIfNegative(collisionIndex);

        var localReceivedAt = TimeZoneInfo.ConvertTime(receivedAt, timeZone);
        var prefix = localReceivedAt.ToString("yyyy-MM-dd_HH-mm-ss_", CultureInfo.InvariantCulture);
        var fileName = Path.GetFileName(originalFileName);
        var sanitizedName = Sanitize(fileName);
        if (sanitizedName.Length == 0)
        {
            sanitizedName = "attachment";
        }

        var extension = Path.GetExtension(sanitizedName);
        var stem = sanitizedName[..(sanitizedName.Length - extension.Length)];
        var suffix = collisionIndex == 0 ? string.Empty : $" ({collisionIndex})";
        var maximumNameLength = MaximumComponentLength - prefix.Length;

        if (suffix.Length + extension.Length >= maximumNameLength)
        {
            extension = extension[..Math.Max(0, maximumNameLength - suffix.Length - 1)];
        }

        var maximumStemLength = Math.Max(1, maximumNameLength - suffix.Length - extension.Length);
        if (stem.Length > maximumStemLength)
        {
            stem = stem[..maximumStemLength];
        }

        if (stem.Length == 0)
        {
            stem = "attachment"[..Math.Min("attachment".Length, maximumStemLength)];
        }

        return $"{prefix}{stem}{suffix}{extension}";
    }

    private static string Sanitize(string fileName)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars().ToHashSet();
        var sanitized = new StringBuilder(fileName.Length);
        foreach (var character in fileName)
        {
            sanitized.Append(invalidCharacters.Contains(character) ? '_' : character);
        }

        return sanitized.ToString().TrimEnd(' ', '.');
    }
}
