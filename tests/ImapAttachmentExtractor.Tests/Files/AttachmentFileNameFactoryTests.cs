using System.Globalization;
using ImapAttachmentExtractor.Files;

namespace ImapAttachmentExtractor.Tests.Files;

public sealed class AttachmentFileNameFactoryTests
{
    [Fact]
    public void CreateName_UsesReceivedLocalTime()
    {
        var receivedAt = new DateTimeOffset(2025, 3, 8, 23, 30, 0, TimeSpan.Zero);
        var timeZone = TimeZoneInfo.CreateCustomTimeZone(
            "UTC-5",
            TimeSpan.FromHours(-5),
            "UTC-5",
            "UTC-5");

        var name = AttachmentFileNameFactory.CreateName(receivedAt, "invoice.pdf", timeZone, senderDomain: "example.com");

        Assert.Equal("20250308183000_example.com_invoice.pdf", name);
    }

    [Fact]
    public void CreateName_ReplacesInvalidWindowsCharacters()
    {
        var receivedAt = new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero);

        var name = AttachmentFileNameFactory.CreateName(receivedAt, "invoice:2025.pdf", TimeZoneInfo.Utc);

        Assert.Equal("20250308183000_unknown_invoice_2025.pdf", name);
    }

    [Fact]
    public void CreateName_AddsCollisionSuffixBeforeExtension()
    {
        var receivedAt = new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero);

        var name = AttachmentFileNameFactory.CreateName(
            receivedAt,
            "invoice.pdf",
            TimeZoneInfo.Utc,
            collisionIndex: 2);

        Assert.Equal("20250308183000_unknown_invoice (2).pdf", name);
    }

    [Fact]
    public void CreateName_TruncatesLongNameToWindowsComponentLimit()
    {
        var receivedAt = new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero);
        var originalName = new string('a', 300) + ".pdf";

        var name = AttachmentFileNameFactory.CreateName(receivedAt, originalName, TimeZoneInfo.Utc);

        Assert.Equal(255, name.Length);
        Assert.EndsWith(".pdf", name, StringComparison.Ordinal);
        Assert.StartsWith("20250308183000_unknown_", name, StringComparison.Ordinal);
    }
}
