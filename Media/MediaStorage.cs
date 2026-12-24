using System.Globalization;
using dpOnDotnet.Media.Thumbnails;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace dpOnDotnet.Media;

public sealed class MediaStorage : IMediaStorage
{
    private const string ThumbnailMirrorDirectory = "dp-thumbnail-cache";

    private readonly StorageOptions options;
    private readonly IMediaFiles files;
    private readonly MediaTree work;
    private readonly StorageProbe probe;
    private readonly ThumbnailMirror? mirror;
    private readonly ILogger logger;

    public MediaStorage(IOptions<StorageOptions> options, IMediaFiles files, TimeProvider clock,
        ILogger<MediaStorage>? logger = null)
    {
        this.options = options.Value;
        ValidateLayout(this.options);
        this.files = files;
        work = new MediaTree(files.WorkRoot);
        probe = new StorageProbe(files, this.options, clock);
        mirror = files.WorkIsOnTheStore
            ? null
            : new ThumbnailMirror(Path.Combine(files.WorkRoot, ThumbnailMirrorDirectory), files);
        this.logger = logger ?? NullLogger<MediaStorage>.Instance;
    }

    public StorageHealth Check() => probe.Check();

    public bool IsMounted() => probe.Check().Available;

    public void EnsureAvailable() => RequireWritable(probe.Check());

    private static void RequireWritable(StorageHealth health)
    {
        if (!health.Available || !health.Writable)
        {
            throw new StorageUnavailableException(health.Message);
        }
    }

    public void EnsureCapacity(long bytes)
    {
        var health = probe.CheckNow();
        RequireWritable(health);
        if (health.FreeBytes < bytes || MediaSpace.Of(files.WorkRoot).FreeBytes < bytes)
        {
            throw new StorageUnavailableException("There is not enough free disk space for this upload.");
        }
    }

    public MediaFile? Find(string key) =>
        MediaNames.IsSafeRelativePath(key) && IsMounted() ? files.Find(key) : null;

    public MediaFile? ResolveLegacyFile(string fileName) =>
        MediaNames.ParseLegacy(fileName) is { } legacy ? Find(legacy.FileName) : null;

    public MediaFile? ResolveAssetFile(string projectId, int assetVersion, string relativePath) =>
        MediaNames.IsSafeId(projectId) && assetVersion >= 1 && MediaNames.IsSafeRelativePath(relativePath)
            ? Find($"{AssetKey(projectId, assetVersion)}/{relativePath}")
            : null;

    public MediaFile? ResolveThumbnail(string projectId) =>
        MediaNames.IsSafeId(projectId)
            ? mirror?.Find(projectId) ?? RefreshThumbnail(projectId)
            : null;

    public MediaFile? RefreshThumbnail(string projectId)
    {
        RequireId(projectId, nameof(projectId));
        var source = Find(ThumbnailKey(projectId)) ?? Find($"{projectId}_720p.jpg");
        if (mirror is null)
        {
            return source;
        }

        if (source is null)
        {
            if (IsMounted())
            {
                mirror.Remove(projectId);
            }

            return null;
        }

        try
        {
            return mirror.Store(projectId, source);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Thumbnail for {ProjectId} is served from the share; the local copy failed.", projectId);
            return source;
        }
    }

    public bool HasLegacyMaster(string projectId) =>
        ResolveLegacyFile($"{projectId}_master.m3u8") is not null;

    public Stream OpenRead(MediaFile file) => files.OpenRead(file);

    public async Task<LocalCopy?> CheckoutAsync(string key, CancellationToken ct)
    {
        var health = probe.Check();
        if (!health.Available)
        {
            throw new StorageUnavailableException(health.Message);
        }

        return Find(key) is { } file ? await files.CheckoutAsync(file, ct) : null;
    }

    public Task<LocalCopy?> CheckoutOutroAsync(bool portrait, CancellationToken ct) =>
        CheckoutAsync(portrait ? options.OutroPortrait : options.OutroLandscape, ct);

    public string StagingDirectory(string jobId)
    {
        RequireId(jobId, nameof(jobId));
        return Path.Combine(WorkDirectory(options.StagingDirectory), jobId);
    }

    public string UploadPath(string jobId)
    {
        RequireId(jobId, nameof(jobId));
        return Path.Combine(WorkDirectory(options.UploadsDirectory), jobId + MediaNames.UploadTempSuffix);
    }

    public string OriginalKey(string projectId, string jobId, string extension)
    {
        RequireId(projectId, nameof(projectId));
        RequireId(jobId, nameof(jobId));
        return MediaNames.IsSafeExtension(extension)
            ? $"{options.OriginalsDirectory}/{projectId}/{jobId}{extension}"
            : throw new ArgumentException("File extension must be empty or a short alphanumeric suffix.", nameof(extension));
    }

    public Task<LocalCopy> KeepAsync(string localPath, string key, CancellationToken ct)
    {
        RequireWritable(probe.CheckNow());
        return files.KeepAsync(localPath, key, ct);
    }

    public async Task SaveThumbnailAsync(string localPath, string projectId, CancellationToken ct)
    {
        RequireId(projectId, nameof(projectId));
        using var kept = await KeepAsync(localPath, ThumbnailKey(projectId), ct);
        mirror?.Remove(projectId);
    }

    public IReadOnlyList<int> PublishedVersions(string projectId)
    {
        RequireId(projectId, nameof(projectId));
        return files.List($"{options.AssetsDirectory}/{projectId}")
            .Where(entry => entry.IsDirectory)
            .Select(entry => int.TryParse(entry.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var version) ? version : 0)
            .Where(version => version > 0)
            .ToList();
    }

    public Task PublishAsync(string stagingDirectory, string projectId, int version, CancellationToken ct)
    {
        RequireId(projectId, nameof(projectId));
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        RequireWritable(probe.CheckNow());
        return files.PublishDirectoryAsync(stagingDirectory, AssetKey(projectId, version), ct);
    }

    private string ThumbnailKey(string projectId) => $"{options.ThumbnailsDirectory}/{projectId}.jpg";

    private string AssetKey(string projectId, int version) =>
        $"{options.AssetsDirectory}/{projectId}/{version.ToString(CultureInfo.InvariantCulture)}";

    private string WorkDirectory(string relativeDirectory)
    {
        if (files.WorkIsOnTheStore)
        {
            EnsureAvailable();
        }

        Directory.CreateDirectory(files.WorkRoot);
        return work.EnsureDirectory(relativeDirectory);
    }

    private static void RequireId(string value, string parameterName)
    {
        if (!MediaNames.IsSafeId(value))
        {
            throw new ArgumentException("Media identifiers must be 1-64 letters, digits, '_' or '-'.", parameterName);
        }
    }

    private static void ValidateLayout(StorageOptions value)
    {
        string[] relativePaths =
        [
            value.ThumbnailsDirectory,
            value.OriginalsDirectory,
            value.UploadsDirectory,
            value.StagingDirectory,
            value.AssetsDirectory,
            value.OutroLandscape,
            value.OutroPortrait,
        ];
        var sentinelValid = string.IsNullOrEmpty(value.SentinelFile) || MediaNames.IsSafeRelativePath(value.SentinelFile);
        if (string.IsNullOrWhiteSpace(value.Root)
            || string.IsNullOrWhiteSpace(value.WorkDirectory)
            || !relativePaths.All(MediaNames.IsSafeRelativePath)
            || !sentinelValid
            || value.MinimumFreeBytes < 0)
        {
            throw new InvalidOperationException(
                "Storage options are invalid: Root and WorkDirectory must be set, directory and sentinel names must be safe relative paths, and MinimumFreeBytes must not be negative.");
        }
    }
}
