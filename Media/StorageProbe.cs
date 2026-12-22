namespace dpOnDotnet.Media;

internal sealed class StorageProbe(IMediaFiles files, StorageOptions options, TimeProvider clock)
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(5);

    private readonly Lock probing = new();
    private volatile Snapshot? latest;

    public StorageHealth Check()
    {
        if (latest is { } snapshot)
        {
            if (IsFresh(snapshot) || !probing.TryEnter())
            {
                return snapshot.Health;
            }
        }
        else
        {
            probing.Enter();
        }

        try
        {
            return latest is { } refreshed && IsFresh(refreshed) ? refreshed.Health : Refresh();
        }
        finally
        {
            probing.Exit();
        }
    }

    public StorageHealth CheckNow()
    {
        lock (probing)
        {
            return Refresh();
        }
    }

    private bool IsFresh(Snapshot snapshot) => clock.GetElapsedTime(snapshot.TakenAt) < CacheLifetime;

    private StorageHealth Refresh()
    {
        var health = Probe();
        latest = new Snapshot(health, clock.GetTimestamp());
        return health;
    }

    private StorageHealth Probe()
    {
        try
        {
            if (files.Unavailability() is { } reason)
            {
                return Unavailable(reason);
            }

            if (!SentinelPresent())
            {
                return Unavailable("Media sentinel file is missing.");
            }

            var space = files.Space();
            var problem = WriteProblem(space);
            return new StorageHealth(true, problem is null, space.FreeBytes, space.TotalBytes, problem ?? "Media storage is ready.");
        }
        catch (StorageUnavailableException exception)
        {
            return Unavailable(exception.Message);
        }
    }

    private string? WriteProblem(MediaSpace space)
    {
        try
        {
            files.VerifyWritable(options.UploadsDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException
            or StorageUnavailableException)
        {
            return "Media uploads directory is not writable.";
        }

        if (space.FreeBytes < options.MinimumFreeBytes)
        {
            return "Free space is below the minimum.";
        }

        return MediaSpace.Of(files.WorkRoot).FreeBytes >= options.MinimumFreeBytes
            ? null
            : "Free space on the working disk is below the minimum.";
    }

    private bool SentinelPresent() =>
        string.IsNullOrEmpty(options.SentinelFile) || files.Find(options.SentinelFile) is not null;

    private static StorageHealth Unavailable(string message) => new(false, false, 0, 0, message);

    private sealed record Snapshot(StorageHealth Health, long TakenAt);
}
