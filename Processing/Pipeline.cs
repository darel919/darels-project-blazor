namespace dpOnDotnet.Processing;

public sealed record PackageRequest(string SourcePath, SourceInfo Source, EncodePlan Plan, string OutputDirectory, string? OutroPath,
    int TimeoutMinutes, int Threads);

public sealed record PackageResult(double DurationSeconds, int Width, int Height, IReadOnlyList<string> Warnings);

public interface IHlsPackager
{
    Task<PackageResult> PackageAsync(PackageRequest request, Action<string, double?> progress, CancellationToken ct);

    Task CreateThumbnailAsync(string sourcePath, SourceInfo source, string outputPath, CancellationToken ct);
}

public sealed record NewUpload(string? ProjectId, string Title, string Description, string CategoryId, string Creator,
    DateTimeOffset RecordedAt, string FileName, long Size);

public sealed record UploadDetails(string Title, string Description, string CategoryId, string Creator, DateTimeOffset RecordedAt);

public interface IJobService
{
    Task UpdateDetailsAsync(string jobId, UploadDetails details, string actor, CancellationToken ct);

    Task<ProcessingJob> CreateUploadAsync(NewUpload upload, string actor, CancellationToken ct);

    Task<ProcessingJob> ReceiveAsync(string jobId, Stream content, string actor, CancellationToken ct);

    Task<AvailableOptions> OptionsAsync(string jobId, CancellationToken ct);

    Task<ProcessingJob> SubmitAsync(string jobId, EncodeChoices choices, string actor, CancellationToken ct);

    Task CancelAsync(string jobId, string actor, CancellationToken ct);

    Task RetryAsync(string jobId, string actor, CancellationToken ct);
}

public interface IJobEvents
{
    void Publish(ProcessingJob job);

    IAsyncEnumerable<ProcessingJob> SubscribeAsync(CancellationToken ct);
}
