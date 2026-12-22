using Microsoft.Extensions.Options;

namespace dpOnDotnet.Media;

public sealed record ProjectStorage(long OriginalBytes, long StreamBytes, long LegacyBytes, long ThumbnailBytes)
{
    public long TotalBytes => OriginalBytes + StreamBytes + LegacyBytes + ThumbnailBytes;
}

public sealed class ProjectInventory(IMediaStorage storage, IOptions<StorageOptions> options)
{
    public ProjectStorage? Measure(string projectId)
    {
        if (!MediaNames.IsSafeId(projectId) || !storage.IsMounted())
        {
            return null;
        }

        var value = options.Value;
        var root = Path.GetFullPath(value.Root);
        var thumbnail = storage.ResolveThumbnail(projectId);
        return new ProjectStorage(
            SizeUnder(Path.Combine(root, value.OriginalsDirectory, projectId), "*"),
            SizeUnder(Path.Combine(root, value.AssetsDirectory, projectId), "*"),
            SizeUnder(root, $"{projectId}_*.*", SearchOption.TopDirectoryOnly, except: thumbnail),
            thumbnail is null ? 0 : new FileInfo(thumbnail).Length);
    }

    private static long SizeUnder(string directory, string pattern, SearchOption depth = SearchOption.AllDirectories,
        string? except = null) =>
        Directory.Exists(directory)
            ? new DirectoryInfo(directory)
                .EnumerateFiles(pattern, new EnumerationOptions
                {
                    RecurseSubdirectories = depth == SearchOption.AllDirectories,
                    AttributesToSkip = FileAttributes.ReparsePoint,
                    IgnoreInaccessible = true,
                })
                .Where(file => except is null || file.Name != Path.GetFileName(except))
                .Sum(file => file.Length)
            : 0;
}
