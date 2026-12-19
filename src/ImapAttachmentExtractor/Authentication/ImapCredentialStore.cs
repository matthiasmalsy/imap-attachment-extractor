using System.Security.Cryptography;
using System.Text;

namespace ImapAttachmentExtractor.Authentication;

public static class ImapCredentialStore
{
    private static readonly byte[] Entropy =
        Encoding.UTF8.GetBytes("ImapAttachmentExtractor IMAP credentials v1");

    public static async Task SaveAsync(
        string dataDirectory,
        string password,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var credentialsDirectory = Path.Combine(dataDirectory, "credentials");
        Directory.CreateDirectory(credentialsDirectory);
        var plaintext = Encoding.UTF8.GetBytes(password);
        var protectedBytes = ProtectedData.Protect(
            plaintext,
            Entropy,
            DataProtectionScope.CurrentUser);
        var path = Path.Combine(credentialsDirectory, "imap-password.dpapi");
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            await File.WriteAllBytesAsync(temporaryPath, protectedBytes, cancellationToken);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(protectedBytes);
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public static async Task<string> LoadAsync(
        string dataDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        var path = Path.Combine(dataDirectory, "credentials", "imap-password.dpapi");
        if (!File.Exists(path))
        {
            throw new InvalidOperationException(
                "The IMAP password was not found. Run setup again.");
        }

        var protectedBytes = await File.ReadAllBytesAsync(path, cancellationToken);
        var plaintext = ProtectedData.Unprotect(
            protectedBytes,
            Entropy,
            DataProtectionScope.CurrentUser);

        try
        {
            var password = Encoding.UTF8.GetString(plaintext);
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    "The protected IMAP password is empty.");
            }

            return password;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(protectedBytes);
        }
    }
}
