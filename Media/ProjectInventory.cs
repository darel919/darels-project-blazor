using Microsoft.Extensions.Options;

namespace dpOnDotnet.Media;

public sealed record ProjectStorage(long OriginalBytes, long StreamBytes, long LegacyBytes, long ThumbnailBytes)
{
    public long TotalBytes => OriginalBytes + StreamBytes + LegacyBytes + ThumbnailBytes;
}

public sealed class ProjectInventory(IMediaStorage storage, IMediaFiles files, IOptions<StorageOptions> options)
{
    public ProjectStorage? Measure(string projectId)
    {
        if (!MediaNames.IsSafeId(projectId) || !storage.IsMounted())
        {
            return null;
        }

        try
        {
            return Read(projectId);
        }
        catch (StorageUnavailableException)
        {
            return null;
        }
    }

    private ProjectStorage Read(string projectId)
    {
        var value = options.Value;
        var thumbnail = storage.ResolveThumbnail(projectId);
        return new ProjectStorage(
            SizeUnder($"{value.OriginalsDirectory}/{projectId}"),
            SizeUnder($"{value.AssetsDirectory}/{projectId}"),
            LegacyBytes(projectId, thumbnail?.Key),
            thumbnail?.Length ?? 0);
    }

    private long SizeUnder(string directory) =>
        files.List(directory).Sum(entry => entry.IsDirectory ? SizeUnder($"{directory}/{entry.Name}") : entry.Length);

    private long LegacyBytes(string projectId, string? thumbnailKey) =>
        files.List("")
            .Where(entry => !entry.IsDirectory && entry.Name != thumbnailKey
                && entry.Name.StartsWith($"{projectId}_", StringComparison.Ordinal))
            .Sum(entry => entry.Length);
}
