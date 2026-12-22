using ImapAttachmentExtractor.Imap;
using MimeKit;

namespace ImapAttachmentExtractor.Tests.Imap;

public sealed class ImapAttachmentReaderTests
{
    [Fact]
    public void CreateMailMessage_RetainsMailWithoutAttachmentsAndExtractsSenderDomain()
    {
        var message = new MimeMessage
        {
            Date = new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero),
            Subject = "Invoice",
            Body = new TextPart("plain") { Text = "body" }
        };
        message.From.Add(new MailboxAddress("Sender", "sender@example.com"));

        var mail = ImapAttachmentReader.CreateMailMessage(message, "123:456", message.Date);

        Assert.Equal("sender@example.com", mail.Sender);
        Assert.Equal("Invoice", mail.Subject);
        Assert.Empty(mail.Attachments);
    }

    [Fact]
    public void CreateMailMessage_UsesSenderDomainForAttachments()
    {
        var message = new MimeMessage
        {
            Date = new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero),
            Body = new MimePart("application", "pdf")
            {
                FileName = "invoice.pdf",
                Content = new MimeContent(new MemoryStream("pdf"u8.ToArray()))
            }
        };
        message.From.Add(new MailboxAddress("Sender", "sender@example.com"));

        var mail = ImapAttachmentReader.CreateMailMessage(message, "123:456", message.Date);

        Assert.Equal("example.com", Assert.Single(mail.Attachments).SenderDomain);
    }

    [Fact]
    public void CreateMailMessage_UsesUnknownDomainWhenSenderIsMissing()
    {
        var message = new MimeMessage
        {
            Body = new MimePart("application", "pdf")
            {
                FileName = "invoice.pdf",
                Content = new MimeContent(new MemoryStream("pdf"u8.ToArray()))
            }
        };

        var mail = ImapAttachmentReader.CreateMailMessage(
            message, "123:456", new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero));

        Assert.Equal("unknown", Assert.Single(mail.Attachments).SenderDomain);
    }

    [Fact]
    public void CreateMessageId_CombinesUidValidityAndUid()
    {
        Assert.Equal("123:456", ImapAttachmentReader.CreateMessageId(123, 456));
    }

    [Fact]
    public void EnumerateNamedAttachments_FindsNestedFilesAndSkipsInlineContent()
    {
        var message = new MimeMessage
        {
            Date = new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero)
        };
        var multipart = new Multipart("mixed");
        var report = new MimePart("application", "pdf")
        {
            FileName = "report.pdf",
            ContentDisposition = new ContentDisposition(ContentDisposition.Attachment),
            Content = new MimeContent(new MemoryStream("report"u8.ToArray()))
        };
        var inline = new MimePart("image", "png")
        {
            FileName = "signature.png",
            ContentDisposition = new ContentDisposition(ContentDisposition.Inline),
            Content = new MimeContent(new MemoryStream("signature"u8.ToArray()))
        };
        multipart.Add(report);
        multipart.Add(inline);
        message.Body = multipart;

        var attachments = ImapAttachmentReader.EnumerateNamedAttachments(
            message,
            "123:456",
            new DateTimeOffset(2025, 3, 8, 18, 30, 0, TimeSpan.Zero));

        Assert.Single(attachments);
        Assert.Equal("report.pdf", attachments[0].FileName);
        Assert.Equal("123:456", attachments[0].MessageId);
        Assert.Equal("0.0", attachments[0].PartId);
    }

    [Fact]
    public void EnumerateNamedAttachments_ThrowsWhenInternalDateIsMissing()
    {
        var message = new MimeMessage();

        Assert.Throws<InvalidDataException>(() =>
            ImapAttachmentReader.EnumerateNamedAttachments(message, "123:456", null));
    }

    [Fact]
    public void ResolveFolderName_ThrowsWhenFolderIsMissing()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ImapAttachmentReader.ResolveFolderName(
                ["INBOX", "INBOX/Archive"],
                "INBOX/Invoices"));
    }

    [Fact]
    public void ResolveFolderName_ThrowsWhenExactNameIsAmbiguous()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ImapAttachmentReader.ResolveFolderName(
                ["INBOX/Invoices", "INBOX/Invoices"],
                "INBOX/Invoices"));
    }
}
