using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace dpOnDotnet.Projects;

public sealed partial class ViewCounter(IProjectStore projects, TimeProvider clock)
{
    private const string DoneStatus = "done";
    private const int PruneThreshold = 4096;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
    private static readonly byte[] ViewerSecret = RandomNumberGenerator.GetBytes(32);

    private readonly Lock gate = new();
    private readonly Dictionary<ViewKey, DateTimeOffset> lastCounted = new();

    public async Task RecordAsync(Project project, IPAddress? remoteAddress, string? userAgent, CancellationToken ct)
    {
        if (IsBot(userAgent) || project.UploadStatus != DoneStatus)
        {
            return;
        }

        var key = new ViewKey(project.Id, ViewerHash(remoteAddress, userAgent));
        if (!TryClaim(key, clock.GetUtcNow()))
        {
            return;
        }

        await projects.IncrementViewsAsync(project.Id, ct);
    }

    private static bool IsBot(string? userAgent) =>
        userAgent is not null && BotPattern().IsMatch(userAgent);

    private static string ViewerHash(IPAddress? remoteAddress, string? userAgent)
    {
        var viewer = Encoding.UTF8.GetBytes($"{remoteAddress}\n{userAgent}");
        return Convert.ToHexString(HMACSHA256.HashData(ViewerSecret, viewer));
    }

    private bool TryClaim(ViewKey key, DateTimeOffset now)
    {
        lock (gate)
        {
            if (lastCounted.TryGetValue(key, out var last) && now - last < Window)
            {
                return false;
            }

            if (lastCounted.Count >= PruneThreshold)
            {
                Prune(now);
            }

            lastCounted[key] = now;
            return true;
        }
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var expired in lastCounted.Where(entry => now - entry.Value >= Window).Select(entry => entry.Key).ToList())
        {
            lastCounted.Remove(expired);
        }

        if (lastCounted.Count >= PruneThreshold)
        {
            lastCounted.Clear();
        }
    }

    [GeneratedRegex("bot|crawler|spider|crawling", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BotPattern();

    private readonly record struct ViewKey(string ProjectId, string ViewerHash);
}
