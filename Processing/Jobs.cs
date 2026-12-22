namespace dpOnDotnet.Processing;

public enum JobState { Uploading, Uploaded, Probing, AwaitingOptions, Queued, Processing, Validating, Ready, Failed, CancelRequested, Canceled }

public sealed record ProcessingJob
{
    public required string Id { get; init; }
    public required string ProjectId { get; init; }
    public required string Owner { get; init; }
    public required string FileName { get; init; }
    public JobState State { get; init; } = JobState.Uploading;
    public string Stage { get; init; } = "";
    public double? Progress { get; init; }
    public string? SourcePath { get; init; }
    public string? SourceSha256 { get; init; }
    public long SourceBytes { get; init; }
    public SourceInfo? Source { get; init; }
    public EncodeChoices? Choices { get; init; }
    public Settings.EncodingSettings? SettingsSnapshot { get; init; }
    public int? SettingsVersion { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public int Attempts { get; init; }
    public int? AssetVersion { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public static class JobTransitions
{
    private static readonly IReadOnlyDictionary<JobState, JobState[]> Allowed = new Dictionary<JobState, JobState[]>
    {
        [JobState.Uploading] = [JobState.Uploaded, JobState.Canceled, JobState.Failed],
        [JobState.Uploaded] = [JobState.Probing, JobState.Canceled, JobState.Failed],
        [JobState.Probing] = [JobState.AwaitingOptions, JobState.Uploaded, JobState.CancelRequested, JobState.Canceled, JobState.Failed],
        [JobState.AwaitingOptions] = [JobState.Queued, JobState.Canceled, JobState.Failed],
        [JobState.Queued] = [JobState.Processing, JobState.Canceled, JobState.Failed],
        [JobState.Processing] = [JobState.Validating, JobState.Queued, JobState.CancelRequested, JobState.Canceled, JobState.Failed],
        [JobState.Validating] = [JobState.Ready, JobState.Queued, JobState.CancelRequested, JobState.Canceled, JobState.Failed],
        [JobState.CancelRequested] = [JobState.Canceled, JobState.Failed],
        [JobState.Failed] = [JobState.Queued, JobState.Uploaded],
        [JobState.Canceled] = [JobState.Queued, JobState.Uploaded],
        [JobState.Ready] = [JobState.Queued],
    };

    public static bool CanMove(JobState from, JobState to) => Allowed[from].Contains(to);
}

public interface IJobStore
{
    Task<ProcessingJob> CreateAsync(ProcessingJob job, CancellationToken ct);
    Task<ProcessingJob?> FindAsync(string id, CancellationToken ct);
    Task<IReadOnlyList<ProcessingJob>> ListAsync(int limit, CancellationToken ct);
    Task<IReadOnlyList<ProcessingJob>> ListForProjectAsync(string projectId, CancellationToken ct);
    Task<ProcessingJob> SaveAsync(ProcessingJob job, JobState expectedState, CancellationToken ct);
    Task<bool> ReportProgressAsync(string id, string stage, double? progress, CancellationToken ct);
    Task<ProcessingJob?> ClaimNextAsync(CancellationToken ct);
    Task<IReadOnlyList<ProcessingJob>> ListInterruptedAsync(CancellationToken ct);
}
