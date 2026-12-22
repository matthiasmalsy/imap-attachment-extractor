namespace ImapAttachmentExtractor.Mail;

public sealed record MailAttachment(
    string MessageId,
    string PartId,
    DateTimeOffset ReceivedAt,
    string FileName,
    Func<CancellationToken, Task<Stream>> OpenContentAsync)
{
    public string SenderDomain { get; init; } = "unknown";
}
