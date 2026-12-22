namespace dpOnDotnet.Media;

public sealed record MediaFile(string Key, long Length, DateTime LastWriteUtc, string? LocalPath = null);

public sealed record MediaEntry(string Name, bool IsDirectory, long Length);

public sealed record MediaSpace(long FreeBytes, long TotalBytes)
{
    public static MediaSpace Of(string path)
    {
        var drive = DriveInfo.GetDrives()
            .Where(drive => drive.IsReady && path.StartsWith(drive.RootDirectory.FullName, StringComparison.Ordinal))
            .MaxBy(drive => drive.RootDirectory.FullName.Length);
        return new MediaSpace(drive?.AvailableFreeSpace ?? 0, drive?.TotalSize ?? 0);
    }
}

public sealed class LocalCopy(string path, bool temporary) : IDisposable
{
    public string Path { get; } = path;

    public void Dispose()
    {
        if (temporary)
        {
            File.Delete(Path);
        }
    }
}

public interface IMediaFiles
{
    string WorkRoot { get; }
    bool WorkIsOnTheStore { get; }
    string? Unavailability();
    MediaSpace Space();
    void VerifyWritable(string directoryKey);
    MediaFile? Find(string key);
    IReadOnlyList<MediaEntry> List(string directoryKey);
    Stream OpenRead(MediaFile file);
    Task<LocalCopy> CheckoutAsync(MediaFile file, CancellationToken ct);
    Task<LocalCopy> KeepAsync(string localPath, string key, CancellationToken ct);
    Task PublishDirectoryAsync(string localDirectory, string key, CancellationToken ct);
}
