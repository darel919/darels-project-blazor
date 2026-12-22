using dpOnDotnet.Media;
using dpOnDotnet.Processing.Jobs;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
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
        var storage = new FileSystemMediaStorage(options, new ContentRoot());

        var layout = new StorageLayout(storage);

        Assert.False(storage.IsMounted());
        Assert.NotNull(layout);
    }

    private sealed class ContentRoot : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;

        public string ApplicationName { get; set; } = "dpOnDotnet.Tests";

        public string ContentRootPath { get; set; } = Path.GetTempPath();

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
