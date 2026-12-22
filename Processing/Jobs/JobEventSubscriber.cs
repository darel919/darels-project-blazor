using System.Runtime.CompilerServices;
using System.Threading.Channels;
using dpOnDotnet.Processing;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobEventSubscriber
{
    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
    });
    private readonly object _gate = new();
    private readonly Dictionary<string, ProcessingJob> _latest = [];
    private readonly Queue<string> _order = new();

    public void Offer(ProcessingJob job)
    {
        lock (_gate)
        {
            if (_latest.ContainsKey(job.Id))
            {
                _latest[job.Id] = job;
            }
            else
            {
                MakeRoomForOneMore();
                _order.Enqueue(job.Id);
                _latest[job.Id] = job;
            }
        }

        _wake.Writer.TryWrite(true);
    }

    public async IAsyncEnumerable<ProcessingJob> ReadAsync([EnumeratorCancellation] CancellationToken ct)
    {
        while (await _wake.Reader.WaitToReadAsync(ct))
        {
            while (_wake.Reader.TryRead(out _))
            {
            }

            foreach (var job in Drain())
            {
                yield return job;
            }
        }
    }

    private void MakeRoomForOneMore()
    {
        if (_order.Count < JobLimits.MaxEventBacklog)
        {
            return;
        }

        _latest.Remove(_order.Dequeue());
    }

    private List<ProcessingJob> Drain()
    {
        lock (_gate)
        {
            var batch = _order.Select(id => _latest[id]).ToList();
            _order.Clear();
            _latest.Clear();
            return batch;
        }
    }
}
