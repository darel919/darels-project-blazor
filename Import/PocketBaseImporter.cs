using System.Text.Json.Nodes;
using dpOnDotnet.Data;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Import;

public sealed class PocketBaseImporter(Database database, string thumbnailsDirectory)
{
    public async Task<ImportReport> RunAsync(ImportArguments arguments, CancellationToken ct)
    {
        var tally = new ImportTally();
        var categories = await ReadCategoriesAsync(arguments.CategoriesPath, tally, ct);
        var projects = await ReadProjectsAsync(arguments.ProjectsPath, tally, ct);
        tally.DuplicateYouTubeIds = CountSharedYouTubeIds(projects);
        var committed = await WriteAsync(arguments, categories, projects, tally, ct);
        var media = arguments.MediaRoot is { } root
            ? ImportMediaCheck.Check(key => File.Exists(Path.Combine(root, key)), thumbnailsDirectory, projects.Where(item => item.Project.Source == ProjectSources.SelfHosted).Select(item => item.Project.Id))
            : null;
        return new ImportReport(
            arguments.DryRun,
            committed,
            tally.Projects.ToCounts(),
            tally.Categories.ToCounts(),
            tally.LinksWritten,
            tally.MissingCategoryReferences,
            tally.DuplicateProjectIds,
            tally.DuplicateCategoryIds,
            tally.DuplicateYouTubeIds,
            tally.UnmappedFields,
            tally.Rejected,
            media);
    }

    private static async Task<List<ImportedCategory>> ReadCategoriesAsync(string path, ImportTally tally, CancellationToken ct)
    {
        var records = await PocketBaseSource.ReadRecordsAsync(path, ct);
        tally.Categories.Source = records.Count;
        return MapRecords(records, tally, tally.Categories, (node, index) => PocketBaseCategoryMapper.Map(node, index),
            imported => imported.Category.Id, tally.DuplicateCategoryIds);
    }

    private static async Task<List<ImportedProject>> ReadProjectsAsync(string path, ImportTally tally, CancellationToken ct)
    {
        var records = await PocketBaseSource.ReadRecordsAsync(path, ct);
        tally.Projects.Source = records.Count;
        return MapRecords(records, tally, tally.Projects, (node, _) => PocketBaseProjectMapper.Map(node),
            imported => imported.Project.Id, tally.DuplicateProjectIds);
    }

    private static List<T> MapRecords<T>(IReadOnlyList<JsonNode?> records, ImportTally tally, EntityTally entity,
        Func<JsonNode?, int, T> map, Func<T, string> idOf, List<string> duplicateIds)
    {
        var accepted = new List<T>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < records.Count; index++)
        {
            try
            {
                var imported = map(records[index], index);
                var id = idOf(imported);
                if (seen.Add(id))
                {
                    accepted.Add(imported);
                }
                else
                {
                    entity.Skipped++;
                    duplicateIds.Add(id);
                }
            }
            catch (RecordRejectedException exception)
            {
                tally.Reject(entity, RecordLabel(records[index], index), exception.Message);
            }
        }

        return accepted;
    }

    private static int CountSharedYouTubeIds(IEnumerable<ImportedProject> projects) =>
        projects
            .Select(item => item.Project.YouTubeId)
            .OfType<string>()
            .GroupBy(id => id, StringComparer.Ordinal)
            .Count(group => group.Count() > 1);

    private static string RecordLabel(JsonNode? node, int index) =>
        node is JsonObject record && record["id"] is JsonValue value && value.TryGetValue<string>(out var id)
            ? id
            : $"index {index}";

    private async Task<bool> WriteAsync(ImportArguments arguments, IEnumerable<ImportedCategory> categories,
        IEnumerable<ImportedProject> projects, ImportTally tally, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var transaction = await connection.BeginSqliteTransactionAsync(ct);
        var writer = new PocketBaseWriter(connection, transaction, tally, arguments.UpdateUnedited);
        await writer.WriteCategoriesAsync(categories, ct);
        await writer.WriteProjectsAsync(projects, ct);
        var commit = !arguments.DryRun && tally.Rejected.Count == 0;
        if (commit)
        {
            await transaction.CommitAsync(ct);
        }
        else
        {
            await transaction.RollbackAsync(ct);
        }

        return commit;
    }
}
