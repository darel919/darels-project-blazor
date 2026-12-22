using dpOnDotnet.Media;

namespace dpOnDotnet.Processing.Jobs;

public sealed class StorageLayout(IMediaStorage storage)
{
    private const string ProbeId = "layout-probe";

    public string UploadsRoot => Parent(storage.UploadPath(ProbeId));

    public string StagingRoot => Parent(storage.StagingDirectory(ProbeId));

    public IReadOnlyList<string> UploadTempFiles()
    {
        var root = UploadsRoot;
        return Directory.Exists(root) ? Directory.GetFiles(root) : [];
    }

    public IReadOnlyList<string> StagingDirectories()
    {
        var root = StagingRoot;
        return Directory.Exists(root) ? Directory.GetDirectories(root) : [];
    }

    public string? UploadJobIdOf(string filePath)
    {
        var name = Path.GetFileName(filePath);
        return name.EndsWith(MediaNames.UploadTempSuffix, StringComparison.Ordinal)
            ? name[..^MediaNames.UploadTempSuffix.Length]
            : null;
    }

    public string? StagingJobIdOf(string directoryPath)
    {
        var jobId = Path.GetFileName(directoryPath);
        return SameLocation(storage.StagingDirectory(jobId), directoryPath) ? jobId : null;
    }

    public IReadOnlyList<(int Version, string Directory)> PublishedVersions(string projectId)
    {
        var root = Parent(storage.AssetDirectory(projectId, 1));
        if (!Directory.Exists(root))
        {
            return [];
        }

        var versions = new List<(int, string)>();
        foreach (var directory in Directory.GetDirectories(root))
        {
            if (int.TryParse(Path.GetFileName(directory), out var version) && version > 0
                && SameLocation(storage.AssetDirectory(projectId, version), directory))
            {
                versions.Add((version, directory));
            }
        }

        return versions;
    }

    private static string Parent(string path) =>
        Path.GetDirectoryName(path) ?? throw new InvalidOperationException("The media storage layout is invalid.");

    private static bool SameLocation(string expected, string actual) =>
        string.Equals(Path.GetFullPath(expected), Path.GetFullPath(actual), StringComparison.Ordinal);
}
