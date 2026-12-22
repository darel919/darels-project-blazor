using System.Globalization;
using Microsoft.Extensions.Options;

namespace dpOnDotnet.Media;

public sealed class FileSystemMediaStorage : IMediaStorage
{
    private readonly StorageOptions options;
    private readonly MediaTree tree;
    private readonly StorageProbe probe;

    public FileSystemMediaStorage(IOptions<StorageOptions> options, IHostEnvironment environment)
    {
        this.options = options.Value;
        ValidateLayout(this.options);
        tree = new MediaTree(Path.GetFullPath(Path.Combine(environment.ContentRootPath, this.options.Root)));
        probe = new StorageProbe(tree, this.options);
    }

    public StorageHealth Check() => probe.Check();

    public bool IsMounted() => probe.IsMounted();

    public void EnsureAvailable()
    {
        var health = probe.Check();
        if (!health.Available || !health.Writable)
        {
            throw new StorageUnavailableException(health.Message);
        }
    }

    public string? ResolveLegacyFile(string fileName) =>
        MediaNames.ParseLegacy(fileName) is { } legacy ? Find(legacy.FileName) : null;

    public string? ResolveAssetFile(string projectId, int assetVersion, string relativePath) =>
        MediaNames.IsSafeId(projectId) && assetVersion >= 1 && MediaNames.IsSafeRelativePath(relativePath)
            ? Find($"{AssetDirectoryRelative(projectId, assetVersion)}/{relativePath}")
            : null;

    public string AssetDirectory(string projectId, int assetVersion)
    {
        RequireAssetAddress(projectId, assetVersion);
        var projectDirectory = WritableDirectory($"{options.AssetsDirectory}/{projectId}");
        return Path.Combine(projectDirectory, assetVersion.ToString(CultureInfo.InvariantCulture));
    }

    public string StagingDirectory(string jobId)
    {
        RequireId(jobId, nameof(jobId));
        return Path.Combine(WritableDirectory(options.StagingDirectory), jobId);
    }

    public string UploadPath(string jobId)
    {
        RequireId(jobId, nameof(jobId));
        return Path.Combine(WritableDirectory(options.UploadsDirectory), jobId + MediaNames.UploadTempSuffix);
    }

    public string OriginalPath(string projectId, string jobId, string extension)
    {
        RequireId(projectId, nameof(projectId));
        RequireId(jobId, nameof(jobId));
        if (!MediaNames.IsSafeExtension(extension))
        {
            throw new ArgumentException("File extension must be empty or a short alphanumeric suffix.", nameof(extension));
        }

        return Path.Combine(WritableDirectory($"{options.OriginalsDirectory}/{projectId}"), jobId + extension);
    }

    public string ThumbnailPath(string projectId)
    {
        RequireId(projectId, nameof(projectId));
        return Path.Combine(WritableDirectory(options.ThumbnailsDirectory), projectId + ".jpg");
    }

    public string? ResolveThumbnail(string projectId) =>
        MediaNames.IsSafeId(projectId)
            ? (Find($"{options.ThumbnailsDirectory}/{projectId}.jpg") ?? Find($"{projectId}_720p.jpg"))
            : null;

    public string? ResolveOutro(bool portrait) =>
        Find(portrait ? options.OutroPortrait : options.OutroLandscape);

    public bool HasLegacyMaster(string projectId) =>
        ResolveLegacyFile($"{projectId}_master.m3u8") is not null;

    private string? Find(string relativePath) => probe.IsMounted() ? tree.FindFile(relativePath) : null;

    private string WritableDirectory(string relativeDirectory)
    {
        EnsureAvailable();
        return tree.EnsureDirectory(relativeDirectory);
    }

    private string AssetDirectoryRelative(string projectId, int assetVersion) =>
        $"{options.AssetsDirectory}/{projectId}/{assetVersion.ToString(CultureInfo.InvariantCulture)}";

    private static void RequireAssetAddress(string projectId, int assetVersion)
    {
        RequireId(projectId, nameof(projectId));
        if (assetVersion < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(assetVersion), assetVersion, "Asset version must be positive.");
        }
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
            || !relativePaths.All(MediaNames.IsSafeRelativePath)
            || !sentinelValid
            || value.MinimumFreeBytes < 0)
        {
            throw new InvalidOperationException(
                "Storage options are invalid: Root must be set, directory and sentinel names must be safe relative paths, and MinimumFreeBytes must not be negative.");
        }
    }
}
