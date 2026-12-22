using dpOnDotnet.Processing;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobProgress(IJobStore jobs, IJobEvents events, ProcessingJob job)
{
    private readonly object _gate = new();
    private ProcessingJob _snapshot = job;
    private (string Stage, double? Progress)? _pending;

    public void Refresh(ProcessingJob latest)
    {
        lock (_gate)
        {
            _snapshot = latest;
        }
    }

    public void Update(string stage, double? progress)
    {
        lock (_gate)
        {
            _pending = (stage, progress);
        }
    }

    public async Task RunAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(JobLimits.ProgressInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                await FlushAsync(ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    public async Task FlushAsync(CancellationToken ct)
    {
        var update = TakePending();
        if (update is null)
        {
            return;
        }

        var (stage, progress) = update.Value;
        if (await jobs.ReportProgressAsync(_snapshot.Id, stage, progress, ct))
        {
            events.Publish(SnapshotWith(stage, progress));
        }
    }

    private (string Stage, double? Progress)? TakePending()
    {
        lock (_gate)
        {
            var pending = _pending;
            _pending = null;
            return pending;
        }
    }

    private ProcessingJob SnapshotWith(string stage, double? progress)
    {
        lock (_gate)
        {
            _snapshot = _snapshot with { Stage = stage, Progress = progress };
            return _snapshot;
        }
    }
}
