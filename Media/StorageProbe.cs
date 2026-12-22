using System.Diagnostics;

namespace dpOnDotnet.Media;

internal sealed class StorageProbe(MediaTree tree, StorageOptions options)
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(5);

    private volatile Snapshot? latest;

    public StorageHealth Check()
    {
        var snapshot = latest;
        if (snapshot is not null && Stopwatch.GetElapsedTime(snapshot.TakenAt) < CacheLifetime)
        {
            return snapshot.Health;
        }

        var health = Probe();
        latest = new Snapshot(health, Stopwatch.GetTimestamp());
        return health;
    }

    public bool IsMounted() => tree.RealRoot() is not null && SentinelPresent();

    private StorageHealth Probe()
    {
        var root = tree.RealRoot();
        if (root is null)
        {
            return Unavailable("Media root is not mounted.");
        }

        if (!SentinelPresent())
        {
            return Unavailable("Media sentinel file is missing.");
        }

        var drive = DriveFor(root);
        var free = drive?.AvailableFreeSpace ?? 0;
        var total = drive?.TotalSize ?? 0;
        if (!CanWrite())
        {
            return new StorageHealth(true, false, free, total, "Media uploads directory is not writable.");
        }

        if (free < options.MinimumFreeBytes)
        {
            return new StorageHealth(true, false, free, total, "Free space is below the minimum.");
        }

        return new StorageHealth(true, true, free, total, "Media storage is ready.");
    }

    private bool SentinelPresent() =>
        string.IsNullOrEmpty(options.SentinelFile) || tree.FindFile(options.SentinelFile) is not null;

    private bool CanWrite()
    {
        try
        {
            var directory = tree.EnsureDirectory(options.UploadsDirectory);
            using var marker = new FileStream(
                Path.Combine(directory, $".write-probe-{Guid.NewGuid():N}.tmp"),
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                1,
                FileOptions.DeleteOnClose);
            marker.WriteByte(0);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;
        }
    }

    private static DriveInfo? DriveFor(string path) =>
        DriveInfo.GetDrives()
            .Where(drive => drive.IsReady && path.StartsWith(drive.RootDirectory.FullName, StringComparison.Ordinal))
            .MaxBy(drive => drive.RootDirectory.FullName.Length);

    private static StorageHealth Unavailable(string message) => new(false, false, 0, 0, message);

    private sealed record Snapshot(StorageHealth Health, long TakenAt);
}
