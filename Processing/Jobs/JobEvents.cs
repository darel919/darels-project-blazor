using System.Runtime.CompilerServices;
using dpOnDotnet.Processing;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobEvents : IJobEvents
{
    private readonly object _gate = new();
    private readonly List<JobEventSubscriber> _subscribers = [];

    public void Publish(ProcessingJob job)
    {
        JobEventSubscriber[] snapshot;
        lock (_gate)
        {
            snapshot = [.. _subscribers];
        }

        foreach (var subscriber in snapshot)
        {
            subscriber.Offer(job);
        }
    }

    public async IAsyncEnumerable<ProcessingJob> SubscribeAsync([EnumeratorCancellation] CancellationToken ct)
    {
        var subscriber = new JobEventSubscriber();
        lock (_gate)
        {
            _subscribers.Add(subscriber);
        }

        try
        {
            await foreach (var job in subscriber.ReadAsync(ct))
            {
                yield return job;
            }
        }
        finally
        {
            lock (_gate)
            {
                _subscribers.Remove(subscriber);
            }
        }
    }
}
