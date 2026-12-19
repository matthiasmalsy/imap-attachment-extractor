using ImapAttachmentExtractor.Authentication;

namespace ImapAttachmentExtractor.Tests.Authentication;

public sealed class ImapCredentialStoreTests
{
    [Theory]
    [InlineData("normal-account-password")]
    [InlineData("provider-issued-app-password")]
    public async Task SaveAndLoad_RoundTripsPasswordForCurrentUser(string password)
    {
        using var directory = new TemporaryDirectory();

        await ImapCredentialStore.SaveAsync(directory.Path, password, CancellationToken.None);

        Assert.Equal(password, await ImapCredentialStore.LoadAsync(directory.Path, CancellationToken.None));
    }

    [Fact]
    public async Task Save_ReplacesExistingPassword()
    {
        using var directory = new TemporaryDirectory();
        await ImapCredentialStore.SaveAsync(directory.Path, "old-password", CancellationToken.None);

        await ImapCredentialStore.SaveAsync(directory.Path, "new-password", CancellationToken.None);

        Assert.Equal("new-password", await ImapCredentialStore.LoadAsync(directory.Path, CancellationToken.None));
    }

    [Fact]
    public async Task Load_MissingPassword_ThrowsInvalidOperationException()
    {
        using var directory = new TemporaryDirectory();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ImapCredentialStore.LoadAsync(directory.Path, CancellationToken.None));

        Assert.Contains("password", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
