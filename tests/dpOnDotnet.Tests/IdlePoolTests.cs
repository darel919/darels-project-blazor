using dpOnDotnet.Media.Smb;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class IdlePoolTests
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    [Fact]
    public void ReusesARecentlyReturnedConnection()
    {
        var clock = new ManualClock();
        using var pool = new IdlePool<Connection>(Lifetime, clock);
        var connection = new Connection();
        pool.Return(connection);
        clock.Advance(Lifetime / 2);

        Assert.True(pool.TryTake(out var taken));
        Assert.Same(connection, taken);
        Assert.False(connection.Disposed);
    }

    [Fact]
    public void ClosesConnectionsThatSatIdleInsteadOfReusingThem()
    {
        var clock = new ManualClock();
        using var pool = new IdlePool<Connection>(Lifetime, clock);
        Connection[] connections = [new(), new()];
        foreach (var connection in connections)
        {
            pool.Return(connection);
        }

        clock.Advance(TimeSpan.FromHours(2));

        Assert.False(pool.TryTake(out _));
        Assert.All(connections, connection => Assert.True(connection.Disposed));
    }

    private sealed class Connection : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    private sealed class ManualClock : TimeProvider
    {
        private long ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks;

        public void Advance(TimeSpan by) => ticks += by.Ticks;
    }
}
