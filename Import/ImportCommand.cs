using System.Text.Json;
using dpOnDotnet.Data;
using dpOnDotnet.Media;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace dpOnDotnet.Import;

public static class ImportCommand
{
    private const int UsageExitCode = 2;
    private const int FailureExitCode = 1;

    private static readonly JsonSerializerOptions ReportOptions = new() { WriteIndented = true };

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken ct)
    {
        ImportArguments arguments;
        try
        {
            arguments = ImportArguments.Parse(args);
            RequireMediaRoot(arguments.MediaRoot);
        }
        catch (ArgumentException exception)
        {
            await Console.Error.WriteLineAsync($"{exception.Message}{Environment.NewLine}{ImportArguments.Usage}");
            return UsageExitCode;
        }

        try
        {
            await services.InitializeDatabaseAsync(ct);
            var importer = new PocketBaseImporter(services.GetRequiredService<Database>(),
                services.GetRequiredService<IOptions<StorageOptions>>().Value.ThumbnailsDirectory);
            var report = await importer.RunAsync(arguments, ct);
            if (arguments.ReportPath is { } reportPath)
            {
                await WriteReportAsync(reportPath, report, ct);
            }

            await Console.Out.WriteLineAsync(Summary(report));
            return report.ExitCode;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or SqliteException)
        {
            await Console.Error.WriteLineAsync($"Import failed: {exception.Message}");
            return FailureExitCode;
        }
    }

    private static void RequireMediaRoot(string? mediaRoot)
    {
        if (mediaRoot is not null && !Directory.Exists(mediaRoot))
        {
            throw new ArgumentException($"Media root {mediaRoot} is not a directory.");
        }
    }

    private static async Task WriteReportAsync(string path, ImportReport report, CancellationToken ct)
    {
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, report, ReportOptions, ct);
    }

    private static string Summary(ImportReport report)
    {
        var lines = new List<string>
        {
            $"Mode: {(report.DryRun ? "dry run" : "import")}. Committed: {(report.Committed ? "yes" : "no")}.",
            $"Projects: source {report.Projects.Source}, imported {report.Projects.Imported}, updated {report.Projects.Updated}, skipped {report.Projects.Skipped}, rejected {report.Projects.Rejected}.",
            $"Categories: source {report.Categories.Source}, imported {report.Categories.Imported}, updated {report.Categories.Updated}, skipped {report.Categories.Skipped}, rejected {report.Categories.Rejected}.",
            $"Category links written: {report.LinksWritten}. Missing category references: {report.MissingCategoryReferences.Count}.",
            $"Duplicates: projects {report.DuplicateProjectIds.Count}, categories {report.DuplicateCategoryIds.Count}, shared YouTube ids {report.DuplicateYouTubeIds}.",
            $"Unmapped fields: {FormatUnmapped(report.UnmappedFields)}.",
        };
        if (report.Media is { } media)
        {
            lines.Add($"Selfhost media: missing master {media.MissingMaster.Count}, missing thumbnail {media.MissingThumbnail.Count}.");
        }

        lines.AddRange(report.Rejected.Select(rejected => $"Rejected {rejected.Record}: {rejected.Reason}"));
        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatUnmapped(IReadOnlyDictionary<string, int> unmapped) =>
        unmapped.Count == 0
            ? "none"
            : string.Join(", ", unmapped.Select(field => $"{field.Key} ({field.Value})"));
}
