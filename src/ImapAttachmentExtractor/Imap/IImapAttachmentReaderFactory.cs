using ImapAttachmentExtractor.Configuration;

namespace ImapAttachmentExtractor.Imap;

public interface IImapAttachmentReaderFactory
{
    Task<IImapAttachmentReader> CreateAsync(
        AppConfiguration configuration,
        string password,
        CancellationToken cancellationToken);
}
