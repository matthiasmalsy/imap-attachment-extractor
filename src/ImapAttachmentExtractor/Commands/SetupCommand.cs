using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using ImapAttachmentExtractor.Configuration;
using ImapAttachmentExtractor.Authentication;
using ImapAttachmentExtractor.Imap;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Security;

namespace ImapAttachmentExtractor.Commands;

public sealed class SetupCommand
{
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly IImapAttachmentReaderFactory _readerFactory;
    private readonly string _configurationPath;
    private readonly string _dataDirectory;

    public SetupCommand(
        TextReader input,
        TextWriter output,
        IImapAttachmentReaderFactory readerFactory,
        string configurationPath,
        string dataDirectory)
    {
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _readerFactory = readerFactory ?? throw new ArgumentNullException(nameof(readerFactory));
        ArgumentException.ThrowIfNullOrWhiteSpace(configurationPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        _configurationPath = Path.GetFullPath(configurationPath);
        _dataDirectory = Path.GetFullPath(dataDirectory);
    }

    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        try
        {
            _output.Write("IMAP host: ");
            var imapHost = ReadRequiredLine("IMAP host");

            _output.Write("IMAP port [993]: ");
            var portText = _input.ReadLine()?.Trim();
            var imapPort = string.IsNullOrWhiteSpace(portText)
                ? 993
                : int.TryParse(portText, out var parsedPort)
                    ? parsedPort
                    : throw new InvalidDataException(
                        "The IMAP port must be a number between 1 and 65535.");
            if (imapPort is < 1 or > 65535)
            {
                throw new InvalidDataException("The IMAP port must be between 1 and 65535.");
            }

            _output.WriteLine("Security mode: 1 = SSL on connect, 2 = STARTTLS");
            _output.Write("Choose [1]: ");
            var securityText = _input.ReadLine()?.Trim();
            var securityMode = string.IsNullOrWhiteSpace(securityText) || securityText == "1"
                ? ImapSecurityMode.SslOnConnect
                : securityText == "2"
                    ? ImapSecurityMode.StartTls
                    : throw new InvalidDataException(
                        "Choose 1 for SSL on connect or 2 for STARTTLS.");

            _output.Write("IMAP username: ");
            var username = ReadRequiredLine("IMAP username");

            _output.Write("Password or app password: ");
            var password = ReadRequiredLine("Password or app password");

            _output.Write("Existing OneDrive-synchronized folder: ");
            var outputDirectory = Path.GetFullPath(ReadRequiredLine("OneDrive folder path"));
            if (!Directory.Exists(outputDirectory))
            {
                throw new DirectoryNotFoundException(
                    $"OneDrive output directory '{outputDirectory}' does not exist.");
            }

            Directory.CreateDirectory(_dataDirectory);
            var configuration = new AppConfiguration(
                imapHost,
                imapPort,
                securityMode,
                username,
                string.Empty,
                outputDirectory,
                _dataDirectory);
            using var reader = await _readerFactory.CreateAsync(
                configuration,
                password,
                cancellationToken);

            var folders = await reader.ListFoldersAsync(cancellationToken);
            if (folders.Count == 0)
            {
                throw new InvalidOperationException("No IMAP folders were found in this account.");
            }

            _output.WriteLine("Available IMAP folders:");
            foreach (var folder in folders)
            {
                _output.WriteLine($"  {folder}");
            }

            _output.Write("Mailbox folder to export: ");
            var mailboxFolder = ReadRequiredLine("IMAP mailbox folder");
            mailboxFolder = ImapAttachmentReader.ResolveFolderName(folders, mailboxFolder);
            await reader.OpenFolderAsync(mailboxFolder, cancellationToken);

            var previousConfiguration = File.Exists(_configurationPath)
                ? AppConfigurationStore.Load(_configurationPath)
                : null;
            var savedConfiguration = configuration with
            {
                MailboxFolder = mailboxFolder,
                LogDebug = previousConfiguration?.LogDebug ?? false,
                AllowedExtensions = previousConfiguration?.AllowedExtensions ?? configuration.AllowedExtensions
            };
            AppConfigurationStore.Save(
                _configurationPath,
                savedConfiguration);
            await ImapCredentialStore.SaveAsync(
                _dataDirectory,
                password,
                cancellationToken);
            _output.WriteLine($"Configuration saved to '{_configurationPath}'.");
            _output.WriteLine("Run 'ImapAttachmentExtractor run' to export attachments.");
            return 0;
        }
        catch (Exception exception) when (
            IsOperationalException(exception)
                || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _output.WriteLine($"Setup failed: {exception.Message}");
            return 1;
        }
    }

    private string ReadRequiredLine(string valueName)
    {
        var value = _input.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"{valueName} is required.");
        }

        return value;
    }

    private static bool IsOperationalException(Exception exception) =>
        exception is IOException
            or UnauthorizedAccessException
            or InvalidOperationException
            or InvalidDataException
            or JsonException
            or HttpRequestException
            or SocketException
            or AuthenticationException
            or ImapProtocolException
            or ImapCommandException
            or CryptographicException;
}
