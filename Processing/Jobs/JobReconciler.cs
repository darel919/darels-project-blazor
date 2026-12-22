using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;
using Microsoft.Extensions.Logging;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobReconciler(IJobStore jobs, JobStateWriter writer, JobArtifacts artifacts, AssetPublisher publisher,
    IProjectStore projects, IAuditLog audit, ILogger<JobReconciler> log)
{
    private const string Actor = "system:reconcile";
    private const string UploadInterruptedMessage = "Upload interrupted, upload again";
    private const string InspectionInterruptedMessage = "Inspection was interrupted. Retry to inspect the file again.";
    private const string TooManyInterruptionsMessage = "Processing was interrupted too many times. Retry the job manually.";

    public async Task ReconcileAsync(DateTimeOffset startedAt, CancellationToken ct)
    {
        var interrupted = await jobs.ListInterruptedAsync(ct);
        foreach (var job in interrupted.Where(job => job.UpdatedAt <= startedAt))
        {
            try
            {
                await RecoverAsync(job, ct);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                log.LogError(exception, "Could not reconcile job {JobId}; it will be reconciled on the next start.", job.Id);
            }
        }
    }

    private Task RecoverAsync(ProcessingJob job, CancellationToken ct) => job.State switch
    {
        JobState.Uploading => FailUploadAsync(job, ct),
        JobState.Uploaded or JobState.Probing => FailInspectionAsync(job, ct),
        JobState.Processing or JobState.Validating => RecoverRunAsync(job, ct),
        JobState.CancelRequested => CancelAsync(job, ct),
        _ => Task.CompletedTask,
    };

    private async Task FailUploadAsync(ProcessingJob job, CancellationToken ct)
    {
        artifacts.DeleteUploadPart(job.Id);
        await writer.ChangeAsync(job, JobState.Failed,
            latest => latest with { Error = UploadInterruptedMessage, Stage = "" }, ct);
        await Record(job, "failed", UploadInterruptedMessage, ct);
    }

    private async Task FailInspectionAsync(ProcessingJob job, CancellationToken ct)
    {
        await writer.ChangeAsync(job, JobState.Failed,
            latest => latest with { Error = InspectionInterruptedMessage, Stage = "" }, ct);
        await Record(job, "failed", InspectionInterruptedMessage, ct);
    }

    private async Task CancelAsync(ProcessingJob job, CancellationToken ct)
    {
        artifacts.DeleteStaging(job.Id);
        await writer.ChangeAsync(job, JobState.Canceled, latest => latest with { Stage = "", Progress = null }, ct);
        await Record(job, "canceled", null, ct);
    }

    private async Task RecoverRunAsync(ProcessingJob job, CancellationToken ct)
    {
        var published = await publisher.RecoverAsync(job.ProjectId, job.Id, ct);
        if (published is not null)
        {
            await FinishPublishedAsync(job, published.Version, ct);
            return;
        }

        artifacts.DeleteStaging(job.Id);
        if (job.Attempts >= JobLimits.MaxRecoveryAttempts)
        {
            await writer.ChangeAsync(job, JobState.Failed,
                latest => latest with { Error = TooManyInterruptionsMessage, Stage = "" }, ct);
            await Record(job, "failed", TooManyInterruptionsMessage, ct);
            return;
        }

        await writer.ChangeAsync(job, JobState.Queued,
            latest => latest with { Attempts = latest.Attempts + 1, Stage = "Queued", Progress = null, Error = null }, ct);
        await Record(job, "requeued", null, ct);
    }

    private async Task FinishPublishedAsync(ProcessingJob job, int version, CancellationToken ct)
    {
        var validating = job.State == JobState.Validating
            ? job
            : await writer.ChangeAsync(job, JobState.Validating, latest => latest with { Stage = "Validating output" }, ct);
        await projects.SetUploadStatusAsync(job.ProjectId, "done", ct);
        await writer.ChangeAsync(validating, JobState.Ready,
            latest => latest with { AssetVersion = version, Stage = "Ready", Progress = null, Error = null }, ct);
        await Record(job, "ready", $"asset version {version}", ct);
    }

    private Task Record(ProcessingJob job, string outcome, string? detail, CancellationToken ct) =>
        audit.WriteAsync(Actor, "job.reconcile", job.Id, outcome, detail, ct);
}
