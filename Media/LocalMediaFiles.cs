namespace dpOnDotnet.Media;

public sealed class LocalMediaFiles(string root) : IMediaFiles
{
    private readonly MediaTree tree = new(root);

    public string WorkRoot => root;

    public bool WorkIsOnTheStore => true;

    public string? Unavailability() => tree.RealRoot() is null ? "Media root is not mounted." : null;

    public MediaSpace Space() => MediaSpace.Of(tree.RealRoot() ?? root);

    public void VerifyWritable(string directoryKey)
    {
        var directory = tree.EnsureDirectory(directoryKey);
        using var marker = new FileStream(
            Path.Combine(directory, $".write-probe-{Guid.NewGuid():N}.tmp"),
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            1,
            FileOptions.DeleteOnClose);
        marker.WriteByte(0);
    }

    public MediaFile? Find(string key)
    {
        if (tree.FindFile(key) is not { } path)
        {
            return null;
        }

        var info = new FileInfo(path);
        return new MediaFile(key, info.Length, info.LastWriteTimeUtc, path);
    }

    public IReadOnlyList<MediaEntry> List(string directoryKey)
    {
        var directory = new DirectoryInfo(Path.Combine(root, directoryKey));
        if (!directory.Exists)
        {
            return [];
        }

        var options = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true };
        return directory.EnumerateFileSystemInfos("*", options)
            .Select(entry => new MediaEntry(entry.Name, entry is DirectoryInfo, entry is FileInfo file ? file.Length : 0))
            .ToList();
    }

    public Stream OpenRead(MediaFile file) => File.OpenRead(file.LocalPath!);

    public Task<LocalCopy> CheckoutAsync(MediaFile file, CancellationToken ct) =>
        Task.FromResult(new LocalCopy(file.LocalPath!, temporary: false));

    public Task<LocalCopy> KeepAsync(string localPath, string key, CancellationToken ct)
    {
        var target = Target(key);
        File.Move(localPath, target, overwrite: true);
        return Task.FromResult(new LocalCopy(target, temporary: false));
    }

    public Task PublishDirectoryAsync(string localDirectory, string key, CancellationToken ct)
    {
        Directory.Move(localDirectory, Target(key));
        return Task.CompletedTask;
    }

    private string Target(string key)
    {
        var separator = key.LastIndexOf('/');
        return Path.Combine(tree.EnsureDirectory(key[..separator]), key[(separator + 1)..]);
    }
}
