using dpOnDotnet.Media;
using Microsoft.Extensions.Options;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class ThumbnailMirrorTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("dp-mirror-").FullName;
    private readonly RemoteShare share;
    private readonly MediaStorage storage;

    public ThumbnailMirrorTests()
    {
        share = new RemoteShare(Path.Combine(root, "share"), Path.Combine(root, "work"));
        var options = Options.Create(new StorageOptions { Root = root, MinimumFreeBytes = 0 });
        storage = new MediaStorage(options, share, TimeProvider.System);
    }

    [Fact]
    public async Task ServesTheLocalCopyWithoutTheShareUntilTheThumbnailIsReplaced()
    {
        await SaveAsync("first");
        storage.ResolveThumbnail("project-1");
        share.Offline = true;

        var copy = storage.ResolveThumbnail("project-1");
        Assert.Equal("first", await File.ReadAllTextAsync(copy!.LocalPath!, TestContext.Current.CancellationToken));

        share.Offline = false;
        await SaveAsync("second");

        var replaced = storage.ResolveThumbnail("project-1");
        Assert.Equal("second", await File.ReadAllTextAsync(replaced!.LocalPath!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task KeepsTheCopyWhileTheShareIsUnreachable()
    {
        await SaveAsync("first");
        storage.ResolveThumbnail("project-1");
        share.Offline = true;

        Assert.Throws<StorageUnavailableException>(() => share.Find("anything"));
        Assert.NotNull(storage.ResolveThumbnail("project-1"));
    }

    public void Dispose() => Directory.Delete(root, recursive: true);

    private async Task SaveAsync(string content)
    {
        var upload = Path.Combine(root, "upload.jpg");
        await File.WriteAllTextAsync(upload, content, TestContext.Current.CancellationToken);
        await storage.SaveThumbnailAsync(upload, "project-1", TestContext.Current.CancellationToken);
    }

    private sealed class RemoteShare : IMediaFiles
    {
        private readonly LocalMediaFiles files;

        public RemoteShare(string shareRoot, string workRoot)
        {
            Directory.CreateDirectory(shareRoot);
            Directory.CreateDirectory(workRoot);
            files = new LocalMediaFiles(shareRoot);
            WorkRoot = workRoot;
        }

        public bool Offline { get; set; }

        public string WorkRoot { get; }

        public bool WorkIsOnTheStore => false;

        public string? Unavailability() => Online().Unavailability();

        public MediaSpace Space() => Online().Space();

        public void VerifyWritable(string directoryKey) => Online().VerifyWritable(directoryKey);

        public MediaFile? Find(string key) => Online().Find(key);

        public IReadOnlyList<MediaEntry> List(string directoryKey) => Online().List(directoryKey);

        public Stream OpenRead(MediaFile file) => Online().OpenRead(file);

        public Task<LocalCopy> CheckoutAsync(MediaFile file, CancellationToken ct) => Online().CheckoutAsync(file, ct);

        public Task<LocalCopy> KeepAsync(string localPath, string key, CancellationToken ct) => Online().KeepAsync(localPath, key, ct);

        public Task PublishDirectoryAsync(string localDirectory, string key, CancellationToken ct) =>
            Online().PublishDirectoryAsync(localDirectory, key, ct);

        private LocalMediaFiles Online() =>
            Offline ? throw new StorageUnavailableException("The media share is unavailable.") : files;
    }
}
