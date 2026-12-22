using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobLifecycle(JobStateWriter writer, JobRunRegistry runs, SourceProbe probe, JobWakeSignal wake, IMediaStorage storage,
    IAuditLog audit)
{
    private static readonly JobState[] PreRunStates =
    [
        JobState.Uploading, JobState.Uploaded, JobState.Probing, JobState.AwaitingOptions, JobState.Queued,
    ];

    public async Task CancelAsync(string jobId, string actor, CancellationToken ct)
    {
        var job = await writer.RequireAsync(jobId, ct);
        if (job.State == JobState.CancelRequested)
        {
            return;
        }

        if (job.State is JobState.Processing or JobState.Validating)
        {
            await writer.ChangeAsync(job, JobState.CancelRequested, ct);
        }
        else if (PreRunStates.Contains(job.State))
        {
            await writer.ChangeAsync(job, JobState.Canceled, latest => latest with { Stage = "", Progress = null }, ct);
        }
        else
        {
            throw new ConflictException($"A job in the {job.State} state cannot be canceled.");
        }

        runs.Cancel(jobId);
        await audit.WriteAsync(actor, "job.cancel", jobId, "requested", null, ct);
    }

    public async Task RetryAsync(string jobId, string actor, CancellationToken ct)
    {
        var job = await writer.RequireAsync(jobId, ct);
        if (job.State is not (JobState.Failed or JobState.Canceled))
        {
            throw new ConflictException("Only failed or canceled jobs can be retried.");
        }

        storage.EnsureAvailable();
        if (job.SourcePath is null || storage.Find(job.SourcePath) is null)
        {
            throw new ConflictException("The uploaded file is not available. Create a new upload.");
        }

        if (job.Source is null || job.Choices is null || job.SettingsSnapshot is null)
        {
            await ReinspectAsync(job, ct);
        }
        else
        {
            await writer.ChangeAsync(job, JobState.Queued, latest => ResetForRun(latest), ct);
            wake.Notify();
        }

        await audit.WriteAsync(actor, "job.retry", jobId, "requested", null, ct);
    }

    private async Task ReinspectAsync(ProcessingJob job, CancellationToken ct)
    {
        using var source = await storage.CheckoutAsync(job.SourcePath!, ct)
            ?? throw new ConflictException("The uploaded file is not available. Create a new upload.");
        var uploaded = await writer.ChangeAsync(job, JobState.Uploaded, latest => ResetForRun(latest) with { Source = null }, ct);
        await probe.InspectAsync(uploaded, source.Path, ct);
    }

    private static ProcessingJob ResetForRun(ProcessingJob job) =>
        job with
        {
            Attempts = job.Attempts + 1,
            Error = null,
            Warnings = [],
            Progress = null,
            Stage = "",
        };
}
