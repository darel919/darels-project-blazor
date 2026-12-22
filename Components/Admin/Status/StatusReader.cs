using dpOnDotnet.Media;
using dpOnDotnet.Processing;

namespace dpOnDotnet.Components.Admin.Status;

public sealed record FailureCount(string Reason, int Count);

public sealed record QueueReport(int Queued, int Running, DateTimeOffset? OldestQueuedAt,
    IReadOnlyList<FailureCount> Failures, bool ScanLimitReached);

public static class StatusReader
{
    public const int QueueScanLimit = 500;

    public static bool IsStorageHealthy(StorageHealth health) => health.Available && health.Writable;

    public static async Task<QueueReport> ReadQueueAsync(IJobStore jobs, CancellationToken ct)
    {
        var recent = await jobs.ListAsync(QueueScanLimit, ct);
        return new QueueReport(
            recent.Count(job => job.State == JobState.Queued),
            recent.Count(job => job.State is JobState.Processing or JobState.Validating),
            recent.Where(job => job.State == JobState.Queued).Min(job => (DateTimeOffset?)job.CreatedAt),
            recent.Where(job => job.State == JobState.Failed)
                .GroupBy(job => job.Error ?? "No reason recorded")
                .Select(group => new FailureCount(group.Key, group.Count()))
                .OrderByDescending(failure => failure.Count)
                .Take(5)
                .ToList(),
            recent.Count >= QueueScanLimit);
    }
}
