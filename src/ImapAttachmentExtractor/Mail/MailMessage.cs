namespace ImapAttachmentExtractor.Mail;

public sealed record MailMessage(
    string MessageId,
    DateTimeOffset SentAt,
    string Sender,
    string Subject,
    IReadOnlyList<MailAttachment> Attachments);
