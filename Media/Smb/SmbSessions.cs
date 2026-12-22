using System.Collections.Concurrent;
using System.Net.Sockets;
using SMBLibrary;
using SMBLibrary.Client;

namespace dpOnDotnet.Media.Smb;

internal sealed class SmbStatusException(NTStatus status) : IOException($"The media share returned {status}.")
{
    public NTStatus Status { get; } = status;
}

internal sealed class SmbSessions(SmbOptions options) : IDisposable
{
    private const int MaxSessions = 8;
    private const int ResponseTimeoutMilliseconds = 30_000;
    private static readonly TimeSpan SlotTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    private readonly ConcurrentBag<Session> idle = [];
    private readonly SemaphoreSlim slots = new(MaxSessions, MaxSessions);

    public T Run<T>(Func<ISMBFileStore, T> operation)
    {
        if (!slots.Wait(SlotTimeout))
        {
            throw new StorageUnavailableException("The media share is not responding.");
        }

        try
        {
            return RunWithReconnect(operation);
        }
        catch (SmbStatusException exception) when (exception.Status == NTStatus.STATUS_DISK_FULL)
        {
            throw new StorageUnavailableException("The media share is full.");
        }
        catch (Exception exception) when (exception is SmbStatusException or SocketException or InvalidOperationException)
        {
            throw new StorageUnavailableException($"The media share is unavailable. {exception.Message}");
        }
        finally
        {
            slots.Release();
        }
    }

    public void Run(Action<ISMBFileStore> operation) => Run(store =>
    {
        operation(store);
        return true;
    });

    public void Dispose()
    {
        while (idle.TryTake(out var session))
        {
            session.Dispose();
        }
    }

    private T RunWithReconnect<T>(Func<ISMBFileStore, T> operation)
    {
        var reused = idle.TryTake(out var session);
        session ??= Connect();
        try
        {
            return RunOn(session, operation);
        }
        catch (Exception) when (reused && session.IsBroken)
        {
            return RunOn(Connect(), operation);
        }
    }

    private T RunOn<T>(Session session, Func<ISMBFileStore, T> operation)
    {
        try
        {
            var result = operation(session.Store);
            idle.Add(session);
            return result;
        }
        catch (Exception exception)
        {
            session.IsBroken = !session.Client.IsConnected || exception is SocketException or InvalidOperationException
                || exception is SmbStatusException { Status: NTStatus.STATUS_IO_TIMEOUT or NTStatus.STATUS_INVALID_SMB
                    or NTStatus.STATUS_USER_SESSION_DELETED or NTStatus.STATUS_NETWORK_NAME_DELETED };
            if (session.IsBroken)
            {
                session.Dispose();
            }
            else
            {
                idle.Add(session);
            }

            throw;
        }
    }

    private void RequireReachableServer()
    {
        using var socket = new TcpClient();
        using var deadline = new CancellationTokenSource(ConnectTimeout);
        try
        {
            socket.ConnectAsync(options.Server, SMB2Client.DirectTCPPort, deadline.Token).AsTask().GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            throw new StorageUnavailableException($"Cannot connect to the media server {options.Server}.");
        }
    }

    private Session Connect()
    {
        RequireReachableServer();
        var client = new SMB2Client(ResponseTimeoutMilliseconds);
        if (!client.Connect(options.Server, SMBTransportType.DirectTCPTransport))
        {
            throw new StorageUnavailableException($"Cannot connect to the media server {options.Server}.");
        }

        var status = client.Login(options.Domain, options.User, options.Password);
        if (status != NTStatus.STATUS_SUCCESS)
        {
            client.Disconnect();
            throw new StorageUnavailableException($"The media server rejected the sign-in ({status}).");
        }

        var store = client.TreeConnect(options.Share, out status);
        if (status != NTStatus.STATUS_SUCCESS)
        {
            client.Disconnect();
            throw new StorageUnavailableException($"Cannot open the media share {options.Share} ({status}).");
        }

        return new Session(client, store);
    }

    private sealed class Session(SMB2Client client, ISMBFileStore store) : IDisposable
    {
        public SMB2Client Client { get; } = client;

        public ISMBFileStore Store { get; } = store;

        public bool IsBroken { get; set; }

        public void Dispose() => Client.Disconnect();
    }
}
