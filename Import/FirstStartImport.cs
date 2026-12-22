using System.Text.Json;
using dpOnDotnet.Data;
using dpOnDotnet.Media;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace dpOnDotnet.Import;

public static class FirstStartImport
{
    public static async Task ImportOnFirstStartAsync(this IServiceProvider services, IConfiguration configuration, CancellationToken ct)
    {
        var projects = configuration["Import:Projects"];
        var categories = configuration["Import:Categories"];
        if (string.IsNullOrEmpty(projects) || string.IsNullOrEmpty(categories))
        {
            return;
        }

        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(FirstStartImport));
        try
        {
            if (await HasProjectsAsync(services.GetRequiredService<Database>(), ct))
            {
                return;
            }

            var storage = services.GetRequiredService<IMediaStorage>();
            using var projectsFile = await RequireAsync(storage, projects, ct);
            using var categoriesFile = await RequireAsync(storage, categories, ct);
            var importer = new PocketBaseImporter(services.GetRequiredService<Database>(),
                services.GetRequiredService<IOptions<StorageOptions>>().Value.ThumbnailsDirectory);
            var report = await importer.RunAsync(
                new ImportArguments(projectsFile.Path, categoriesFile.Path, null, false, null, false), ct);
            Log(log, report);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or SqliteException
            or StorageUnavailableException)
        {
            log.LogError(exception, "The first start import failed. Fix the cause and restart the app.");
        }
    }

    private static async Task<LocalCopy> RequireAsync(IMediaStorage storage, string key, CancellationToken ct) =>
        await storage.CheckoutAsync(key, ct)
        ?? throw new FileNotFoundException($"The import file {key} was not found in the media storage.");

    private static async Task<bool> HasProjectsAsync(Database database, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM projects)";
        return (long)(await command.ExecuteScalarAsync(ct))! != 0;
    }

    private static void Log(ILogger log, ImportReport report)
    {
        log.LogInformation("First start import committed: {Committed}. Projects imported: {Projects}. Categories imported: {Categories}.",
            report.Committed, report.Projects.Imported, report.Categories.Imported);
        foreach (var rejected in report.Rejected)
        {
            log.LogError("Import rejected {Record}: {Reason}", rejected.Record, rejected.Reason);
        }
    }
}
