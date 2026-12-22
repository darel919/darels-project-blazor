namespace dpOnDotnet.Processing.Jobs;

public static class JobLimits
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 5000;
    public const int MaxCreatorLength = 200;
    public const int MaxFileNameLength = 120;
    public const int MaxRecoveryAttempts = 3;
    public const int CopyBufferBytes = 1024 * 1024;
    public const int MaxThumbnailBytes = 10 * 1024 * 1024;
    public const int MaxEventBacklog = 256;
    public static readonly TimeSpan FallbackWake = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan SweepInterval = TimeSpan.FromHours(1);
    public static readonly TimeSpan ThumbnailTimeout = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan WorkerErrorBackoff = TimeSpan.FromSeconds(10);
    public const string PublishMarkerName = "dp-job.json";
    public const string ThumbnailFileName = "thumbnail.jpg";
    public const string ThumbnailTempSuffix = ".tmp";
}

public sealed class PayloadTooLargeException(string message) : Exception(message);
