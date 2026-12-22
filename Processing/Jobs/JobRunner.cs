using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Settings;
using Microsoft.Extensions.Logging;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobRunner(JobPipeline pipeline, JobStateWriter writer, IJobStore jobs, IJobEvents events, JobRunRegistry runs,
    JobArtifacts artifacts, JobWakeSignal wake, IAuditLog audit, ILogger<JobRunner> log)
{
    private const string Worker = "system:worker";
    private const string UnexpectedStopMessage = "Processing stopped unexpectedly. Retry to run it again.";
    private const string GenericFailureMessage = "Processing failed. Retry, or check the server logs.";
    private const string UnsupportedMessage = "The source could not be packaged with the selected options.";

    public async Task RunAsync(ProcessingJob claimed, CancellationToken stoppingToken)
    {
        var run = runs.Begin(claimed.Id, stoppingToken);
        try
        {
            await ExecuteAsync(claimed, run.Token, stoppingToken);
        }
        finally
        {
            runs.End(claimed.Id);
            artifacts.DeleteStaging(claimed.Id);
            wake.Notify();
        }
    }

    private async Task ExecuteAsync(ProcessingJob claimed, CancellationToken token, CancellationToken stoppingToken)
    {
        var progress = new JobProgress(jobs, events, claimed);
        using var reporterStop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var reporter = progress.RunAsync(reporterStop.Token);
        try
        {
            var ready = await pipeline.RunAsync(claimed, progress, token);
            await audit.WriteAsync(Worker, "job.ready", ready.Id, "ready", $"asset version {ready.AssetVersion}", CancellationToken.None);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException)
        {
            await FinishStoppedAsync(claimed.Id);
        }
        catch (Exception exception)
        {
            await FinishFailedAsync(claimed.Id, exception);
        }
        finally
        {
            reporterStop.Cancel();
            await reporter;
        }
    }

    private async Task FinishStoppedAsync(string jobId)
    {
        var latest = await writer.RequireAsync(jobId, CancellationToken.None);
        var canceled = latest.State == JobState.CancelRequested;
        var target = canceled ? JobState.Canceled : JobState.Failed;
        var message = canceled ? null : UnexpectedStopMessage;
        await writer.TryChangeAsync(latest, target, job => job with { Error = message, Stage = "" }, CancellationToken.None);
        await audit.WriteAsync(Worker, canceled ? "job.canceled" : "job.stopped", jobId, target.ToString(), message, CancellationToken.None);
    }

    private async Task FinishFailedAsync(string jobId, Exception exception)
    {
        var message = Describe(exception);
        if (exception is JobFailure or PlanException or UnsupportedMediaException)
        {
            log.LogWarning("Job {JobId} rejected: {Reason}", jobId, message);
        }
        else
        {
            log.LogError(exception, "Job {JobId} failed unexpectedly.", jobId);
        }

        var latest = await writer.RequireAsync(jobId, CancellationToken.None);
        var target = latest.State == JobState.CancelRequested ? JobState.Canceled : JobState.Failed;
        await writer.TryChangeAsync(latest, target, job => job with { Error = message, Stage = "" }, CancellationToken.None);
        await audit.WriteAsync(Worker, "job.failed", jobId, target.ToString(), message, CancellationToken.None);
    }

    private static string Describe(Exception exception) => exception switch
    {
        JobFailure or PlanException or StorageUnavailableException => exception.Message,
        UnsupportedMediaException => UnsupportedMessage,
        _ => GenericFailureMessage,
    };
}
