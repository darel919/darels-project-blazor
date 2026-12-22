using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class SiteHost : IAsyncDisposable
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan StatusTimeout = TimeSpan.FromSeconds(30);
    private readonly ConcurrentQueue<string> recentLines = new();
    private readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly string root;
    private readonly Process process;
    private bool launched;

    private SiteHost(string root, string origin, Process process)
    {
        this.root = root;
        Origin = origin;
        this.process = process;
    }

    public string Origin { get; }

    public static async Task<SiteHost> StartAsync(
        string root, CancellationToken ct, params (string Key, string Value)[] overrides)
    {
        var origin = $"http://127.0.0.1:{FreePort()}";
        var host = new SiteHost(root, origin, Launch(root, origin, overrides));
        try
        {
            await host.WaitUntilLiveAsync(ct);
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    public Task<HttpResponseMessage> GetAsync(string pathAndQuery, CancellationToken ct) =>
        client.GetAsync(Origin + pathAndQuery, ct);

    public async Task<HttpResponseMessage> WaitForStatusAsync(string pathAndQuery, HttpStatusCode expected, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(StatusTimeout);
        while (true)
        {
            var response = await GetAsync(pathAndQuery, deadline.Token);
            if (response.StatusCode == expected)
            {
                return response;
            }

            response.Dispose();
            await Task.Delay(250, deadline.Token);
        }
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        if (launched)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            await process.WaitForExitAsync(CancellationToken.None);
        }

        process.Dispose();
        DeleteRoot();
    }

    private static Process Launch(string root, string origin, (string Key, string Value)[] overrides)
    {
        var startInfo = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = root,
        };
        startInfo.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "dpOnDotnet.dll"));
        foreach (var (key, value) in Settings(root, origin).Concat(overrides))
        {
            startInfo.Environment[key] = value;
        }

        return new Process { StartInfo = startInfo };
    }

    private static IEnumerable<(string Key, string Value)> Settings(string root, string origin)
    {
        yield return ("ASPNETCORE_ENVIRONMENT", "Production");
        yield return ("ASPNETCORE_URLS", origin);
        yield return ("PublicOrigin", origin);
        yield return ("Database__Path", Path.Combine(root, "dp.db"));
        yield return ("DataProtection__KeysPath", Path.Combine(root, "keys"));
        yield return ("Storage__Root", Path.Combine(root, "media"));
        yield return ("Storage__WorkDirectory", Path.Combine(root, "work"));
        yield return ("Storage__SentinelFile", SiteSeed.SentinelName);
        yield return ("Storage__MinimumFreeBytes", "0");
        yield return ("Logging__LogLevel__Default", "Warning");
    }

    private async Task WaitUntilLiveAsync(CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(StartupTimeout);
        process.OutputDataReceived += (_, line) => Keep(line.Data);
        process.ErrorDataReceived += (_, line) => Keep(line.Data);
        process.Start();
        launched = true;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        while (true)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"The site exited during startup with code {process.ExitCode}.\n{Log()}");
            }

            if (await IsLiveAsync(deadline.Token))
            {
                return;
            }

            await Task.Delay(100, deadline.Token);
        }
    }

    private async Task<bool> IsLiveAsync(CancellationToken ct)
    {
        try
        {
            using var response = await GetAsync("/health/live", ct);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private void Keep(string? line)
    {
        if (line is null)
        {
            return;
        }

        recentLines.Enqueue(line);
        while (recentLines.Count > 200)
        {
            recentLines.TryDequeue(out _);
        }
    }

    private string Log() => string.Join('\n', recentLines);

    private void DeleteRoot()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }
}
