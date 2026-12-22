using dpOnDotnet.Projects;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Import;

internal sealed class PocketBaseWriter(SqliteConnection connection, SqliteTransaction transaction, ImportTally tally, bool updateUnedited)
{
    private const string Origin = "pocketbase";

    private readonly Dictionary<string, bool> categoryExists = new(StringComparer.Ordinal);

    public async Task WriteCategoriesAsync(IEnumerable<ImportedCategory> categories, CancellationToken ct)
    {
        foreach (var imported in categories)
        {
            tally.CountUnmapped(imported.UnmappedFields);
            await WriteCategoryAsync(imported.Category, ct);
        }
    }

    public async Task WriteProjectsAsync(IEnumerable<ImportedProject> projects, CancellationToken ct)
    {
        foreach (var imported in projects)
        {
            tally.CountUnmapped(imported.UnmappedFields);
            await WriteProjectAsync(imported.Project, ct);
        }
    }

    private async Task WriteCategoryAsync(Category category, CancellationToken ct)
    {
        var existing = await CategoryRows.FindVersionAsync(connection, transaction, category.Id, ct);
        if (existing is null)
        {
            await CategoryRows.InsertAsync(connection, transaction, category, Origin, ct);
            tally.Categories.Imported++;
            return;
        }

        if (updateUnedited && await CategoryRows.ReplaceImportedAsync(connection, transaction, category, ct) == 1)
        {
            tally.Categories.Updated++;
            return;
        }

        tally.Categories.Skipped++;
    }

    private async Task WriteProjectAsync(Project project, CancellationToken ct)
    {
        var existing = await ProjectRows.FindVersionAsync(connection, transaction, project.Id, ct);
        if (existing is null)
        {
            var (linked, missing) = await ResolveCategoriesAsync(project, ct);
            await ProjectRows.InsertAsync(connection, transaction, linked, Origin, ct);
            RecordLinks(project, linked, missing);
            tally.Projects.Imported++;
            return;
        }

        if (updateUnedited)
        {
            var (linked, missing) = await ResolveCategoriesAsync(project, ct);
            if (await ProjectRows.ReplaceImportedAsync(connection, transaction, linked, ct) == 1)
            {
                RecordLinks(project, linked, missing);
                tally.Projects.Updated++;
                return;
            }
        }

        tally.Projects.Skipped++;
    }

    private async Task<(Project Project, IReadOnlyList<string> Missing)> ResolveCategoriesAsync(Project project, CancellationToken ct)
    {
        var linked = new List<string>(project.CategoryIds.Count);
        var missing = new List<string>();
        foreach (var categoryId in project.CategoryIds)
        {
            if (await CategoryExistsAsync(categoryId, ct))
            {
                linked.Add(categoryId);
            }
            else
            {
                missing.Add(categoryId);
            }
        }

        return (project with { CategoryIds = linked }, missing);
    }

    private void RecordLinks(Project project, Project linked, IReadOnlyList<string> missing)
    {
        tally.LinksWritten += linked.CategoryIds.Count;
        tally.MissingCategoryReferences.AddRange(missing.Select(categoryId => new MissingCategoryReference(project.Id, categoryId)));
    }

    private async Task<bool> CategoryExistsAsync(string categoryId, CancellationToken ct)
    {
        if (!categoryExists.TryGetValue(categoryId, out var exists))
        {
            exists = await CategoryRows.FindVersionAsync(connection, transaction, categoryId, ct) is not null;
            categoryExists[categoryId] = exists;
        }

        return exists;
    }
}
