using System.Text.Json.Nodes;
using dpOnDotnet.Data;
using dpOnDotnet.Import;
using dpOnDotnet.Projects;
using Microsoft.Data.Sqlite;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class PocketBaseImportTests : IDisposable
{
    private const string Timestamp = "2024-01-01 10:00:00.000Z";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dp-import-" + Guid.NewGuid().ToString("N"));
    private readonly Database _database;
    private readonly PocketBaseImporter _importer;
    private readonly string _projectsPath;
    private readonly string _categoriesPath;

    public PocketBaseImportTests()
    {
        _database = new Database(Path.Combine(_root, "dp.db"));
        _importer = new PocketBaseImporter(_database, "dpThumbnails");
        _projectsPath = Path.Combine(_root, "projects.json");
        _categoriesPath = Path.Combine(_root, "categories.json");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task First_import_keeps_unicode_optional_fields_and_shared_categories()
    {
        await Migrations.ApplyAsync(_database, CancellationToken.None);
        WriteCategories(
            Category("cat-shared", "Partagée 東京 ✓", exclusive: true),
            Category("cat-plain", "Plain"));
        WriteProjects(
            Project("p-unicode", "Café 東京 🎬", categories: ["cat-shared"]),
            Project("p-youtube", "Second", source: ProjectSources.YouTube, youtubeId: "yt-1", categories: ["cat-shared"]));

        var report = await ImportAsync();

        Assert.True(report.Committed);
        Assert.False(report.DryRun);
        Assert.Equal(new EntityCounts(2, 2, 0, 0, 0), report.Projects);
        Assert.Equal(new EntityCounts(2, 2, 0, 0, 0), report.Categories);
        Assert.Equal(2, report.LinksWritten);
        Assert.Empty(report.MissingCategoryReferences);
        await using var connection = await _database.OpenTunedAsync(CancellationToken.None);
        var unicode = (await ProjectRows.FindAsync(connection, null, "p-unicode", CancellationToken.None))!;
        Assert.Equal("Café 東京 🎬", unicode.Title);
        Assert.Equal("", unicode.Description);
        Assert.Equal("", unicode.Creator);
        Assert.Null(unicode.YouTubeId);
        Assert.Null(unicode.YouTubeJson);
        Assert.False(unicode.IsHidden);
        Assert.Equal(0, unicode.TotalViews);
        Assert.Equal("done", unicode.UploadStatus);
        Assert.Equal(new[] { "cat-shared" }, unicode.CategoryIds);
        var youtube = (await ProjectRows.FindAsync(connection, null, "p-youtube", CancellationToken.None))!;
        Assert.Equal("yt-1", youtube.YouTubeId);
        Assert.Equal(new[] { "cat-shared" }, youtube.CategoryIds);
        var shared = (await CategoryRows.FindAsync(connection, null, "cat-shared", CancellationToken.None))!;
        Assert.Equal("Partagée 東京 ✓", shared.Title);
        Assert.Equal("", shared.Description);
        Assert.True(shared.IsExclusive);
        Assert.False(shared.IsHidden);
        Assert.Equal(2, await CountAsync(connection, "SELECT COUNT(*) FROM project_categories"));
    }

    [Fact]
    public async Task Rerun_does_not_duplicate_rows_or_links()
    {
        await Migrations.ApplyAsync(_database, CancellationToken.None);
        WriteCategories(Category("cat-1", "One"));
        WriteProjects(Project("p-1", "First", categories: ["cat-1"]));

        Assert.True((await ImportAsync()).Committed);
        var second = await ImportAsync();

        Assert.True(second.Committed);
        Assert.Equal(new EntityCounts(1, 0, 0, 1, 0), second.Projects);
        Assert.Equal(new EntityCounts(1, 0, 0, 1, 0), second.Categories);
        Assert.Equal(0, second.LinksWritten);
        await using var connection = await _database.OpenTunedAsync(CancellationToken.None);
        Assert.Equal(1, await CountAsync(connection, "SELECT COUNT(*) FROM projects"));
        Assert.Equal(1, await CountAsync(connection, "SELECT COUNT(*) FROM categories"));
        Assert.Equal(1, await CountAsync(connection, "SELECT COUNT(*) FROM project_categories"));
    }

    [Fact]
    public async Task Author_edited_project_survives_update_unedited_while_untouched_ones_refresh()
    {
        await Migrations.ApplyAsync(_database, CancellationToken.None);
        WriteCategories(Category("cat-1", "One"));
        WriteProjects(
            Project("p-edited", "Original", categories: ["cat-1"]),
            Project("p-untouched", "Original two", categories: ["cat-1"]));
        await ImportAsync();

        await using (var connection = await _database.OpenTunedAsync(CancellationToken.None))
        {
            var existing = (await ProjectRows.FindAsync(connection, null, "p-edited", CancellationToken.None))!;
            await using var transaction = await connection.BeginSqliteTransactionAsync(CancellationToken.None);
            var edited = existing with { Title = "Author edit", Description = "Written by author" };
            Assert.Equal(1, await ProjectRows.UpdateAsync(connection, transaction, edited, CancellationToken.None));
            await transaction.CommitAsync(CancellationToken.None);
        }

        WriteProjects(
            Project("p-edited", "Source changed", categories: []),
            Project("p-untouched", "Source changed two", categories: ["cat-1"]));
        var report = await ImportAsync(updateUnedited: true);

        Assert.True(report.Committed);
        Assert.Equal(1, report.Projects.Updated);
        Assert.Equal(1, report.Projects.Skipped);
        await using var verify = await _database.OpenTunedAsync(CancellationToken.None);
        var kept = (await ProjectRows.FindAsync(verify, null, "p-edited", CancellationToken.None))!;
        Assert.Equal("Author edit", kept.Title);
        Assert.Equal("Written by author", kept.Description);
        Assert.Equal(2, kept.Version);
        Assert.Equal(new[] { "cat-1" }, kept.CategoryIds);
        var refreshed = (await ProjectRows.FindAsync(verify, null, "p-untouched", CancellationToken.None))!;
        Assert.Equal("Source changed two", refreshed.Title);
    }

    [Fact]
    public async Task Missing_category_references_and_duplicate_ids_are_reported()
    {
        await Migrations.ApplyAsync(_database, CancellationToken.None);
        WriteCategories(Category("cat-1", "One"), Category("cat-1", "Duplicate"));
        WriteProjects(
            Project("p-1", "First", categories: ["cat-1", "cat-missing"]),
            Project("p-1", "Duplicate", categories: []));

        var report = await ImportAsync();

        Assert.True(report.Committed);
        Assert.Equal(new[] { "cat-1" }, report.DuplicateCategoryIds);
        Assert.Equal(new[] { "p-1" }, report.DuplicateProjectIds);
        var missing = Assert.Single(report.MissingCategoryReferences);
        Assert.Equal("p-1", missing.ProjectId);
        Assert.Equal("cat-missing", missing.CategoryId);
        await using var connection = await _database.OpenTunedAsync(CancellationToken.None);
        var project = (await ProjectRows.FindAsync(connection, null, "p-1", CancellationToken.None))!;
        Assert.Equal("First", project.Title);
        Assert.Equal(new[] { "cat-1" }, project.CategoryIds);
        Assert.Equal(1, await CountAsync(connection, "SELECT COUNT(*) FROM projects"));
        Assert.Equal(1, await CountAsync(connection, "SELECT COUNT(*) FROM categories"));
    }

    [Fact]
    public async Task Dry_run_reports_work_but_leaves_the_database_unchanged()
    {
        await Migrations.ApplyAsync(_database, CancellationToken.None);
        WriteCategories(Category("cat-1", "One"));
        WriteProjects(Project("p-1", "First", categories: ["cat-1"]));

        var report = await ImportAsync(dryRun: true);

        Assert.True(report.DryRun);
        Assert.False(report.Committed);
        Assert.Equal(1, report.Projects.Imported);
        Assert.Equal(1, report.Categories.Imported);
        await using (var connection = await _database.OpenTunedAsync(CancellationToken.None))
        {
            Assert.Equal(0, await CountAsync(connection, "SELECT COUNT(*) FROM projects"));
            Assert.Equal(0, await CountAsync(connection, "SELECT COUNT(*) FROM categories"));
            Assert.Equal(0, await CountAsync(connection, "SELECT COUNT(*) FROM project_categories"));
        }

        Assert.True((await ImportAsync()).Committed);
        await using var verify = await _database.OpenTunedAsync(CancellationToken.None);
        Assert.Equal(1, await CountAsync(verify, "SELECT COUNT(*) FROM projects"));
    }

    private Task<ImportReport> ImportAsync(bool dryRun = false, bool updateUnedited = false) =>
        _importer.RunAsync(
            new ImportArguments(_projectsPath, _categoriesPath, null, dryRun, null, updateUnedited),
            CancellationToken.None);

    private void WriteCategories(params JsonObject[] records) =>
        File.WriteAllText(_categoriesPath, new JsonArray(records).ToJsonString());

    private void WriteProjects(params JsonObject[] records) =>
        File.WriteAllText(_projectsPath, new JsonObject { ["items"] = new JsonArray(records) }.ToJsonString());

    private static JsonObject Category(string id, string title, bool exclusive = false) => new()
    {
        ["id"] = id,
        ["title"] = title,
        ["desc"] = null,
        ["isHidden"] = false,
        ["isExclusive"] = exclusive,
        ["created"] = Timestamp,
        ["updated"] = Timestamp,
    };

    private static JsonObject Project(
        string id,
        string title,
        string source = ProjectSources.SelfHosted,
        string youtubeId = "",
        string[]? categories = null)
    {
        var record = new JsonObject
        {
            ["id"] = id,
            ["title"] = title,
            ["desc"] = null,
            ["creator"] = null,
            ["source"] = source,
            ["created"] = Timestamp,
            ["updated"] = Timestamp,
            ["isHidden"] = null,
            ["total_views"] = null,
            ["upload_status"] = new JsonObject { ["status"] = "done" },
            ["yt_vid_id"] = youtubeId,
            ["yt_data"] = null,
        };
        if (categories is not null)
        {
            var array = new JsonArray();
            foreach (var category in categories)
            {
                array.Add(category);
            }

            record["category"] = array;
        }

        return record;
    }

    private static async Task<int> CountAsync(SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (int)(long)(await command.ExecuteScalarAsync())!;
    }
}
