using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Jobs;

public sealed class StorageSweeper(StorageLayout layout, IMediaStorage storage, IJobStore jobs, JobRunRegistry runs,
    ISettingsStore settings, TimeProvider clock)
{
    public async Task SweepAsync(CancellationToken ct)
    {
        if (!storage.IsMounted())
        {
            return;
        }

        var retention = TimeSpan.FromHours((await settings.CurrentAsync(ct)).Settings.StagingRetentionHours);
        var cutoff = clock.GetUtcNow() - retention;
        foreach (var file in layout.UploadTempFiles())
        {
            if (layout.UploadJobIdOf(file) is { } jobId && await IsStaleAsync(jobId, file, cutoff, ct))
            {
                File.Delete(file);
            }
        }

        foreach (var directory in layout.StagingDirectories())
        {
            if (layout.StagingJobIdOf(directory) is { } jobId && await IsStaleAsync(jobId, directory, cutoff, ct))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private async Task<bool> IsStaleAsync(string jobId, string path, DateTimeOffset cutoff, CancellationToken ct)
    {
        if (runs.IsActive(jobId))
        {
            return false;
        }

        var job = await jobs.FindAsync(jobId, ct);
        if (job is not null && IsInFlight(job.State))
        {
            return false;
        }

        return File.GetLastWriteTimeUtc(path) < cutoff.UtcDateTime;
    }

    private static bool IsInFlight(JobState state) =>
        state is JobState.Uploading or JobState.Uploaded or JobState.Probing or JobState.Queued or JobState.Processing
            or JobState.Validating or JobState.CancelRequested;
}
