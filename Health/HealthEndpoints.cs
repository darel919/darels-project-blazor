using dpOnDotnet.Data;
using dpOnDotnet.Media;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Health;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapDarelHealth(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health/live", () => Results.Ok(new LivenessReport("live"))).AllowAnonymous();
        endpoints.MapGet("/health/ready", ReadyAsync).AllowAnonymous();
        return endpoints;
    }

    private static async Task<IResult> ReadyAsync(Database database, IMediaStorage storage, ILoggerFactory loggers, CancellationToken ct)
    {
        var logger = loggers.CreateLogger("dpOnDotnet.Health");
        var databaseReady = await DatabaseIsReachableAsync(database, logger, ct);
        var storageHealth = storage.Check();
        var storageReady = storageHealth.Available && storageHealth.Writable;
        if (!storageReady)
        {
            logger.LogWarning("Media storage is not ready: {Reason}", storageHealth.Message);
        }

        var ready = databaseReady && storageReady;
        var report = new ReadinessReport(
            ready ? "ready" : "unavailable",
            databaseReady ? "ok" : "failed",
            storageReady ? "ok" : "failed");
        return Results.Json(report, statusCode: ready ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<bool> DatabaseIsReachableAsync(Database database, ILogger logger, CancellationToken ct)
    {
        try
        {
            await using var connection = await database.OpenAsync(ct);
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            return await command.ExecuteScalarAsync(ct) is 1L;
        }
        catch (Exception exception) when (exception is SqliteException or IOException)
        {
            logger.LogWarning(exception, "Database readiness check failed.");
            return false;
        }
    }
}

public sealed record LivenessReport(string Status);

public sealed record ReadinessReport(string Status, string Database, string Storage);
