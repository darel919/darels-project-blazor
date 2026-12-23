using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace dpOnDotnet.Media.Smb;

internal sealed class IdlePool<T>(TimeSpan lifetime, TimeProvider clock) : IDisposable where T : class, IDisposable
{
    private readonly ConcurrentStack<(T Item, long ReturnedAt)> idle = new();

    public void Return(T item) => idle.Push((item, clock.GetTimestamp()));

    public bool TryTake([NotNullWhen(true)] out T? item)
    {
        while (idle.TryPop(out var entry))
        {
            if (clock.GetElapsedTime(entry.ReturnedAt) < lifetime)
            {
                item = entry.Item;
                return true;
            }

            entry.Item.Dispose();
        }

        item = null;
        return false;
    }

    public void Dispose()
    {
        while (idle.TryPop(out var entry))
        {
            entry.Item.Dispose();
        }
    }
}
