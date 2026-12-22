using ImapAttachmentExtractor.Mail;

namespace ImapAttachmentExtractor.Imap;

public interface IImapAttachmentReader : IDisposable
{
    Task<IReadOnlyList<string>> ListFoldersAsync(CancellationToken cancellationToken);
    Task OpenFolderAsync(string folderName, CancellationToken cancellationToken);
    IAsyncEnumerable<MailMessage> ReadFolderMessagesAsync(
        string folderName,
        CancellationToken cancellationToken);
    IAsyncEnumerable<MailAttachment> ReadFolderAttachmentsAsync(
        string folderName,
        CancellationToken cancellationToken);
}
