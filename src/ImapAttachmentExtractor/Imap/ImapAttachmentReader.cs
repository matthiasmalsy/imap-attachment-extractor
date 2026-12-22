using System.Runtime.CompilerServices;
using ImapAttachmentExtractor.Mail;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MimeKit;

namespace ImapAttachmentExtractor.Imap;

public sealed class ImapAttachmentReader : IImapAttachmentReader
{
    private readonly ImapClient _client;

    public ImapAttachmentReader(ImapClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    public async Task<IReadOnlyList<string>> ListFoldersAsync(CancellationToken cancellationToken)
    {
        var folders = await _client.GetFoldersAsync(
            _client.PersonalNamespaces[0],
            StatusItems.None,
            false,
            cancellationToken);
        return folders
            .Select(folder => folder.FullName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray();
    }

    public async Task OpenFolderAsync(
        string folderName,
        CancellationToken cancellationToken)
    {
        var folderNames = await ListFoldersAsync(cancellationToken);
        var resolvedFolderName = ResolveFolderName(folderNames, folderName);
        var folder = await _client.GetFolderAsync(resolvedFolderName, cancellationToken);
        await folder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
    }

    public async IAsyncEnumerable<MailMessage> ReadFolderMessagesAsync(
        string folderName,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderName);

        var folderNames = await ListFoldersAsync(cancellationToken);
        var resolvedFolderName = ResolveFolderName(folderNames, folderName);
        var folder = await _client.GetFolderAsync(resolvedFolderName, cancellationToken);
        await folder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
        var uids = await folder.SearchAsync(SearchQuery.All, cancellationToken);
        var summaries = await folder.FetchAsync(
            uids,
            MessageSummaryItems.InternalDate,
            cancellationToken);
        var internalDates = summaries.ToDictionary(
            summary => summary.UniqueId,
            summary => summary.InternalDate);

        foreach (var uid in uids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var message = await folder.GetMessageAsync(uid, cancellationToken);
            if (!internalDates.TryGetValue(uid, out var receivedAt) ||
                receivedAt is null)
            {
                throw new InvalidDataException(
                    $"IMAP message '{folder.UidValidity}:{uid.Id}' has no InternalDate.");
            }

            var messageId = CreateMessageId(folder.UidValidity, uid.Id);
            yield return CreateMailMessage(message, messageId, receivedAt.Value);
        }
    }

    public async IAsyncEnumerable<MailAttachment> ReadFolderAttachmentsAsync(
        string folderName,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var message in ReadFolderMessagesAsync(folderName, cancellationToken))
        {
            foreach (var attachment in message.Attachments)
            {
                yield return attachment;
            }
        }
    }

    public static string CreateMessageId(uint uidValidity, uint uid) =>
        $"{uidValidity}:{uid}";

    public static MailMessage CreateMailMessage(
        MimeMessage message,
        string messageId,
        DateTimeOffset receivedAt)
    {
        ArgumentNullException.ThrowIfNull(message);
        var sender = message.From.Mailboxes.FirstOrDefault()?.Address ?? string.Empty;
        var separator = sender.LastIndexOf('@');
        var domain = separator >= 0 ? sender[(separator + 1)..] : "unknown";
        if (Uri.CheckHostName(domain) != UriHostNameType.Dns)
        {
            domain = "unknown";
        }

        var attachments = EnumerateNamedAttachments(message, messageId, receivedAt)
            .Select(attachment => attachment with { SenderDomain = domain })
            .ToArray();
        return new MailMessage(messageId, message.Date, sender, message.Subject ?? string.Empty, attachments);
    }

    public static string ResolveFolderName(
        IReadOnlyList<string> availableFolders,
        string requestedFolderName)
    {
        ArgumentNullException.ThrowIfNull(availableFolders);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedFolderName);

        var matches = availableFolders
            .Where(folderName => string.Equals(
                folderName,
                requestedFolderName,
                StringComparison.Ordinal))
            .ToArray();

        if (matches.Length == 0)
        {
            throw new InvalidOperationException(
                $"IMAP folder '{requestedFolderName}' was not found.");
        }

        if (matches.Length != 1)
        {
            throw new InvalidOperationException(
                $"IMAP folder '{requestedFolderName}' is ambiguous.");
        }

        return matches[0];
    }

    public static IReadOnlyList<MailAttachment> EnumerateNamedAttachments(
        MimeMessage message,
        string messageId,
        DateTimeOffset? receivedAt)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (receivedAt is null)
        {
            throw new InvalidDataException(
                $"IMAP message '{messageId}' has no InternalDate.");
        }

        var attachments = new List<MailAttachment>();
        EnumerateNamedAttachments(
            message.Body,
            messageId,
            receivedAt.Value,
            "0",
            attachments);
        return attachments;
    }

    private static void EnumerateNamedAttachments(
        MimeEntity? entity,
        string messageId,
        DateTimeOffset receivedAt,
        string parentPath,
        ICollection<MailAttachment> attachments)
    {
        if (entity is MimePart part)
        {
            var isInline = part.ContentDisposition?.Disposition?
                .Equals(ContentDisposition.Inline, StringComparison.OrdinalIgnoreCase) == true;
            if (!string.IsNullOrWhiteSpace(part.FileName) && !isInline)
            {
                attachments.Add(new MailAttachment(
                    messageId,
                    parentPath,
                    receivedAt,
                    part.FileName,
                    _ => Task.FromResult(part.Content?.Open() ??
                        throw new InvalidDataException(
                            $"IMAP attachment '{part.FileName}' in message '{messageId}' has no content."))));
            }

            return;
        }

        if (entity is not Multipart multipart)
        {
            return;
        }

        for (var index = 0; index < multipart.Count; index++)
        {
            var childPath = $"{parentPath}.{index}";
            EnumerateNamedAttachments(
                multipart[index],
                messageId,
                receivedAt,
                childPath,
                attachments);
        }
    }

    public void Dispose()
    {
        if (_client.IsConnected)
        {
            _client.Disconnect(true);
        }

        _client.Dispose();
    }
}
