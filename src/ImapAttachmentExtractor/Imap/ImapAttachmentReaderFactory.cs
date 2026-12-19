using ImapAttachmentExtractor.Configuration;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Security;

namespace ImapAttachmentExtractor.Imap;

public sealed class ImapAttachmentReaderFactory : IImapAttachmentReaderFactory
{
    public async Task<IImapAttachmentReader> CreateAsync(
        AppConfiguration configuration,
        string password,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var client = new ImapClient();
        try
        {
            var socketOptions = configuration.SecurityMode switch
            {
                ImapSecurityMode.SslOnConnect => SecureSocketOptions.SslOnConnect,
                ImapSecurityMode.StartTls => SecureSocketOptions.StartTls,
                ImapSecurityMode.None => SecureSocketOptions.None,
                _ => throw new InvalidDataException("The IMAP security mode is invalid.")
            };

            await client.ConnectAsync(
                configuration.ImapHost,
                configuration.ImapPort,
                socketOptions,
                cancellationToken);
            await client.AuthenticateAsync(
                configuration.Username,
                password,
                cancellationToken);

            return new ImapAttachmentReader(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}
