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
}
