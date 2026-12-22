using dpOnDotnet.Projects;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobRunRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<string, CancellationTokenSource> _runs = new(StringComparer.Ordinal);

    public CancellationTokenSource Begin(string jobId, CancellationToken parent)
    {
        lock (_gate)
        {
            if (_runs.ContainsKey(jobId))
            {
                throw new ConflictException("The job is already running.");
            }

            var source = CancellationTokenSource.CreateLinkedTokenSource(parent);
            _runs[jobId] = source;
            return source;
        }
    }

    public bool Cancel(string jobId)
    {
        lock (_gate)
        {
            if (!_runs.TryGetValue(jobId, out var source))
            {
                return false;
            }

            source.Cancel();
            return true;
        }
    }

    public bool IsActive(string jobId)
    {
        lock (_gate)
        {
            return _runs.ContainsKey(jobId);
        }
    }

    public void End(string jobId)
    {
        lock (_gate)
        {
            if (_runs.Remove(jobId, out var source))
            {
                source.Dispose();
            }
        }
    }
}
