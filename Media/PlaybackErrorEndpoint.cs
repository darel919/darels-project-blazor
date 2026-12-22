using System.Threading.RateLimiting;

namespace dpOnDotnet.Media;

public sealed record PlaybackErrorReport(string? ProjectId, int Code, bool Started = false);

public static class PlaybackErrorEndpoint
{
    private const int ReportsPerMinute = 30;
    private const int MaxReportBytes = 256;
    private const int HighestMediaErrorCode = 4;

    public static void MapPlaybackErrors(this IEndpointRouteBuilder endpoints)
    {
        var limiter = PartitionedRateLimiter.Create<string, string>(viewer =>
            RateLimitPartition.GetFixedWindowLimiter(viewer, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = ReportsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
        var log = endpoints.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(PlaybackErrorEndpoint));
        endpoints.MapPost("/api/playback-errors", (PlaybackErrorReport report, HttpContext http) =>
                Record(report, limiter, http.Connection.RemoteIpAddress?.ToString() ?? "unknown", log))
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(MaxReportBytes));
    }

    private static IResult Record(PlaybackErrorReport report, PartitionedRateLimiter<string> limiter, string viewer,
        ILogger log)
    {
        if (!MediaNames.IsSafeId(report.ProjectId) || report.Code is < 0 or > HighestMediaErrorCode)
        {
            return TypedResults.BadRequest();
        }

        using var lease = limiter.AttemptAcquire(viewer);
        if (!lease.IsAcquired)
        {
            return TypedResults.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        Log(report, log);
        return TypedResults.NoContent();
    }

    private static void Log(PlaybackErrorReport report, ILogger log)
    {
        if (report.Started)
        {
            log.LogInformation("Playback started for project {ProjectId}.", report.ProjectId);
            return;
        }

        log.LogWarning("Playback error {Code} reported for project {ProjectId}.", report.Code, report.ProjectId);
    }
}
