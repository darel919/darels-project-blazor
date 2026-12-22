using dpOnDotnet.Media;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class MediaTreeTests : IDisposable
{
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, "dp media ünïcode " + Guid.NewGuid().ToString("N"));

    public MediaTreeTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Root_with_spaces_and_unicode_resolves_and_creates_layout()
    {
        var storage = Storage();
        var thumbnail = Path.Combine(_root, "dpThumbnails", "project-1.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(thumbnail)!);
        File.WriteAllText(thumbnail, "jpeg");

        Assert.True(storage.IsMounted());
        Assert.Equal(thumbnail, storage.ResolveThumbnail("project-1"));
        Assert.Equal(Path.Combine(_root, "dpThumbnails", "project-2.jpg"), storage.ThumbnailPath("project-2"));
        Assert.Equal(Path.Combine(_root, "dp-assets", "project-1", "3"), storage.AssetDirectory("project-1", 3));
        Assert.True(Directory.Exists(Path.Combine(_root, "dp-assets", "project-1")));
    }

    [Fact]
    public void Missing_assets_and_unmounted_roots_return_null()
    {
        var storage = Storage();
        Assert.Null(storage.ResolveThumbnail("absent"));
        Assert.Null(storage.ResolveAssetFile("project-1", 1, "master.m3u8"));
        Assert.Null(storage.ResolveLegacyFile($"{Guid.NewGuid()}_master.m3u8"));
        Assert.False(storage.HasLegacyMaster("absent"));

        var unmounted = Storage(Path.Combine(_root, "not-mounted"));
        Assert.False(unmounted.IsMounted());
        Assert.Null(unmounted.ResolveThumbnail("absent"));
    }

    [Fact]
    public void Parent_and_absolute_segments_are_rejected()
    {
        var storage = Storage();
        File.WriteAllText(Path.Combine(_root, "secret.txt"), "secret");
        var tree = new MediaTree(_root);

        Assert.Null(storage.ResolveAssetFile("project-1", 1, "../secret.txt"));
        Assert.Null(storage.ResolveAssetFile("project-1", 1, "nested/../../secret.txt"));
        Assert.Null(storage.ResolveAssetFile("project-1", 1, "/etc/passwd"));
        Assert.Null(tree.FindFile("../secret.txt"));
        Assert.Null(tree.FindFile("/etc/passwd"));
        Assert.Throws<ArgumentException>(() => storage.AssetDirectory("../project-1", 1));
        Assert.Throws<ArgumentException>(() => storage.ThumbnailPath(".."));
    }

    [Fact]
    public void Symlink_escaping_the_root_is_rejected_while_an_inside_link_resolves()
    {
        var outside = Path.Combine(AppContext.BaseDirectory, "dp-outside-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        try
        {
            File.WriteAllText(Path.Combine(outside, "escaped.txt"), "outside");
            Directory.CreateDirectory(Path.Combine(_root, "inside"));
            File.WriteAllText(Path.Combine(_root, "inside", "kept.txt"), "inside");
            Directory.CreateSymbolicLink(Path.Combine(_root, "escape"), outside);
            Directory.CreateSymbolicLink(Path.Combine(_root, "alias"), Path.Combine(_root, "inside"));
            var tree = new MediaTree(_root);

            Assert.Null(tree.FindFile("escape/escaped.txt"));
            Assert.Equal(Path.Combine(_root, "inside", "kept.txt"), tree.FindFile("alias/kept.txt"));
            Assert.Equal(Path.Combine(_root, "inside", "kept.txt"), tree.FindFile("inside/kept.txt"));
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    private FileSystemMediaStorage Storage(string? root = null) =>
        new(Options.Create(new StorageOptions { Root = root ?? _root, MinimumFreeBytes = 0 }), new ContentRoot());

    private sealed class ContentRoot : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;

        public string ApplicationName { get; set; } = "dpOnDotnet.Tests";

        public string ContentRootPath { get; set; } = Path.GetTempPath();

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
