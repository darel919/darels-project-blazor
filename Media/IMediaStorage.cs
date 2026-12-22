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
    string? ResolveLegacyFile(string fileName);
    string? ResolveAssetFile(string projectId, int assetVersion, string relativePath);
    string AssetDirectory(string projectId, int assetVersion);
    string StagingDirectory(string jobId);
    string UploadPath(string jobId);
    string OriginalPath(string projectId, string jobId, string extension);
    string ThumbnailPath(string projectId);
    string? ResolveThumbnail(string projectId);
    string? ResolveOutro(bool portrait);
    bool HasLegacyMaster(string projectId);
}

public static class MediaUrls
{
    public static string Thumbnail(string projectId) => $"/thumb?id={Uri.EscapeDataString(projectId)}";

    public static string LegacyMaster(string projectId) => $"/watch/segment/{Uri.EscapeDataString(projectId)}";

    public static string AssetMaster(string projectId, int version) => $"/media/{Uri.EscapeDataString(projectId)}/{version}/master.m3u8";
}
