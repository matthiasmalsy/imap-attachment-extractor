using System.Text.Json.Serialization;

namespace ImapAttachmentExtractor.Configuration;

public enum ImapSecurityMode
{
    SslOnConnect,
    StartTls,
    None
}

public sealed record AppConfiguration
{
    [JsonConstructor]
    public AppConfiguration(
        string imapHost,
        int imapPort,
        ImapSecurityMode securityMode,
        string username,
        string mailboxFolder,
        string outputDirectory,
        string dataDirectory)
    {
        ImapHost = imapHost;
        ImapPort = imapPort;
        SecurityMode = securityMode;
        Username = username;
        MailboxFolder = mailboxFolder;
        OutputDirectory = outputDirectory;
        DataDirectory = dataDirectory;
    }

    public string ImapHost { get; init; } = string.Empty;
    public int ImapPort { get; init; } = 993;
    public ImapSecurityMode SecurityMode { get; init; } = ImapSecurityMode.SslOnConnect;
    public string Username { get; init; } = string.Empty;
    public string MailboxFolder { get; init; } = string.Empty;
    public string OutputDirectory { get; init; } = string.Empty;
    public string DataDirectory { get; init; } = string.Empty;
    public bool LogDebug { get; init; }
    public string AllowedExtensions { get; init; } = "pdf,xml,p7m";
}
