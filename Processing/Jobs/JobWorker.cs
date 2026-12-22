using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobWorker(JobReconciler reconciler, StorageSweeper sweeper, ISettingsStore settings, IJobStore jobs,
    JobRunner runner, JobWakeSignal wake, IMediaStorage storage, TimeProvider clock, ILogger<JobWorker> log) : BackgroundService
{
    private readonly List<Task> _running = [];
    private readonly DateTimeOffset _startedAt = clock.GetUtcNow();
    private DateTimeOffset _nextSweep = DateTimeOffset.MinValue;
    private bool _reconciled;
    private bool _paused;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunPassAsync(stoppingToken);
                await wake.WaitAsync(JobLimits.FallbackWake, stoppingToken);
            }
        }
        finally
        {
            await Task.WhenAll(_running);
        }
    }

    private async Task RunPassAsync(CancellationToken ct)
    {
        try
        {
            _running.RemoveAll(task => task.IsCompleted);
            await ReconcileWhenMountedAsync(ct);
            if (_reconciled && StorageAcceptsJobs())
            {
                await ClaimUpToLimitAsync(ct);
            }

            await SweepWhenDueAsync(ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.LogError(exception, "Job worker pass failed; retrying after a pause.");
            await Task.Delay(JobLimits.WorkerErrorBackoff, ct);
        }
    }

    private async Task ReconcileWhenMountedAsync(CancellationToken ct)
    {
        if (_reconciled || !storage.IsMounted())
        {
            return;
        }

        await reconciler.ReconcileAsync(_startedAt, ct);
        _reconciled = true;
    }

    private bool StorageAcceptsJobs()
    {
        var health = storage.Check();
        var ready = health is { Available: true, Writable: true };
        if (!ready && !_paused)
        {
            log.LogWarning("Job claiming paused: {Reason}", health.Message);
        }

        _paused = !ready;
        return ready;
    }

    private async Task ClaimUpToLimitAsync(CancellationToken ct)
    {
        while (true)
        {
            var limit = (await settings.CurrentAsync(ct)).Settings.ConcurrentJobs;
            if (_running.Count >= limit)
            {
                return;
            }

            var claimed = await jobs.ClaimNextAsync(ct);
            if (claimed is null)
            {
                return;
            }

            _running.Add(RunSafelyAsync(claimed, ct));
        }
    }

    private async Task RunSafelyAsync(ProcessingJob claimed, CancellationToken ct)
    {
        try
        {
            await runner.RunAsync(claimed, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.LogError(exception, "Job {JobId} could not complete its run.", claimed.Id);
        }
    }

    private async Task SweepWhenDueAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (now < _nextSweep)
        {
            return;
        }

        _nextSweep = now + JobLimits.SweepInterval;
        try
        {
            await sweeper.SweepAsync(ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.LogError(exception, "Storage sweep failed; it will run again later.");
        }
    }
}
