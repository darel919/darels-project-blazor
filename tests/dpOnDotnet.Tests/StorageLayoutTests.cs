using dpOnDotnet.Media;
using dpOnDotnet.Processing.Jobs;
using Microsoft.Extensions.Options;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class StorageLayoutTests
{
    [Fact]
    public void Layout_is_built_without_touching_unmounted_media()
    {
        var missingRoot = Path.Combine(Path.GetTempPath(), "dp-unmounted-" + Guid.NewGuid().ToString("N"));
        var options = Options.Create(new StorageOptions { Root = missingRoot, SentinelFile = "dp-media-root" });
        var storage = new MediaStorage(options, new LocalMediaFiles(missingRoot), TimeProvider.System);

        var layout = new StorageLayout(storage);

        Assert.False(storage.IsMounted());
        Assert.NotNull(layout);
    }

    [Fact]
    public async Task Write_right_after_the_sentinel_disappears_is_refused()
    {
        var root = Directory.CreateTempSubdirectory("dp-sentinel-").FullName;
        try
        {
            var sentinel = Path.Combine(root, "dp-media-root");
            File.WriteAllText(sentinel, string.Empty);
            var options = Options.Create(new StorageOptions { Root = root, SentinelFile = "dp-media-root", MinimumFreeBytes = 0 });
            var storage = new MediaStorage(options, new LocalMediaFiles(root), TimeProvider.System);
            Directory.CreateDirectory(Path.Combine(root, options.Value.UploadsDirectory));
            Assert.True(storage.Check().Writable);
            File.Delete(sentinel);

            await Assert.ThrowsAsync<StorageUnavailableException>(() =>
                storage.KeepAsync(Path.Combine(root, "missing"), "dpThumbnails/a.jpg", TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
