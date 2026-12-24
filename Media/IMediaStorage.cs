namespace dpOnDotnet.Media;

public sealed class StorageOptions
{
    public string Root { get; set; } = ".data/media";
    public string ThumbnailsDirectory { get; set; } = "dpThumbnails";
    public string OriginalsDirectory { get; set; } = "dp-originals";
    public string UploadsDirectory { get; set; } = "dp-uploads";
    public string StagingDirectory { get; set; } = "dp-staging";
    public string AssetsDirectory { get; set; } = "dp-assets";
    public string OutroLandscape { get; set; } = "dpProcessor/outro/landscape.mp4";
    public string OutroPortrait { get; set; } = "dpProcessor/outro/portrait.mp4";
    public string WorkDirectory { get; set; } = ".data/work";
    public string SentinelFile { get; set; } = "";
    public long MinimumFreeBytes { get; set; } = 2L * 1024 * 1024 * 1024;
}

public sealed record StorageHealth(bool Available, bool Writable, long FreeBytes, long TotalBytes, string Message);

public sealed class StorageUnavailableException(string message) : Exception(message);

public interface IMediaStorage
{
    StorageHealth Check();
    bool IsMounted();
    void EnsureAvailable();
    void EnsureCapacity(long bytes);
    MediaFile? Find(string key);
    MediaFile? ResolveLegacyFile(string fileName);
    MediaFile? ResolveAssetFile(string projectId, int assetVersion, string relativePath);
    MediaFile? ResolveThumbnail(string projectId);
    MediaFile? RefreshThumbnail(string projectId);
    bool HasLegacyMaster(string projectId);
    Stream OpenRead(MediaFile file);
    Task<LocalCopy?> CheckoutAsync(string key, CancellationToken ct);
    Task<LocalCopy?> CheckoutOutroAsync(bool portrait, CancellationToken ct);
    string StagingDirectory(string jobId);
    string UploadPath(string jobId);
    string OriginalKey(string projectId, string jobId, string extension);
    Task<LocalCopy> KeepAsync(string localPath, string key, CancellationToken ct);
    Task SaveThumbnailAsync(string localPath, string projectId, CancellationToken ct);
    IReadOnlyList<int> PublishedVersions(string projectId);
    Task PublishAsync(string stagingDirectory, string projectId, int version, CancellationToken ct);
}

public static class MediaUrls
{
    public static string Thumbnail(string projectId) => $"/thumb?id={Uri.EscapeDataString(projectId)}";

    public static string LegacyMaster(string projectId) => $"/watch/segment/{Uri.EscapeDataString(projectId)}";

    public static string AssetMaster(string projectId, int version) => $"/media/{Uri.EscapeDataString(projectId)}/{version}/master.m3u8";
}
