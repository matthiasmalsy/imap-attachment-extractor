using ImapAttachmentExtractor.Storage;

namespace ImapAttachmentExtractor.Tests.Storage;

public sealed class ProcessingStateStoreTests
{
    [Fact]
    public async Task GetAsync_MissingAttachmentReturnsNull()
    {
        using var directory = new TemporaryDirectory();
        using var store = new ProcessingStateStore(Path.Combine(directory.Path, "state.sqlite"));

        var record = await store.GetAsync("message-1", "part-1", CancellationToken.None);

        Assert.Null(record);
    }

    [Fact]
    public async Task TryReserveAsync_ReservesUniqueOutputPathAndTracksCompletion()
    {
        using var directory = new TemporaryDirectory();
        using var store = new ProcessingStateStore(Path.Combine(directory.Path, "state.sqlite"));
        var outputPath = Path.Combine(directory.Path, "invoice.pdf");

        Assert.True(await store.TryReserveAsync("message-1", "part-1", outputPath, CancellationToken.None));
        Assert.False(await store.TryReserveAsync("message-2", "part-1", outputPath, CancellationToken.None));
        Assert.Equal(
            new ProcessingRecord(outputPath, ProcessingStatus.Pending),
            await store.GetAsync("message-1", "part-1", CancellationToken.None));

        await store.MarkCompletedAsync("message-1", "part-1", CancellationToken.None);

        Assert.Equal(
            new ProcessingRecord(outputPath, ProcessingStatus.Completed),
            await store.GetAsync("message-1", "part-1", CancellationToken.None));
    }

    [Fact]
    public async Task TryReserveAsync_DoesNotReuseUidAcrossUidValidityChanges()
    {
        using var directory = new TemporaryDirectory();
        using var store = new ProcessingStateStore(Path.Combine(directory.Path, "state.sqlite"));

        Assert.True(await store.TryReserveAsync(
            "123:456",
            "0.1",
            Path.Combine(directory.Path, "first.pdf"),
            CancellationToken.None));
        Assert.True(await store.TryReserveAsync(
            "124:456",
            "0.1",
            Path.Combine(directory.Path, "second.pdf"),
            CancellationToken.None));

        Assert.NotNull(await store.GetAsync("123:456", "0.1", CancellationToken.None));
        Assert.NotNull(await store.GetAsync("124:456", "0.1", CancellationToken.None));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
