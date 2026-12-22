using dpOnDotnet.Data;
using dpOnDotnet.Projects;
using Microsoft.Data.Sqlite;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class ProjectListingTests : IDisposable
{
    private static readonly DateTimeOffset Epoch = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dp-listing-" + Guid.NewGuid().ToString("N"));
    private readonly Database _database;

    public ProjectListingTests()
    {
        _database = new Database(Path.Combine(_root, "dp.db"));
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
    public async Task Search_ignores_case_matches_unicode_text_and_pages_split_at_the_boundaries()
    {
        await Migrations.ApplyAsync(_database, CancellationToken.None);
        await using var connection = await _database.OpenTunedAsync(CancellationToken.None);
        await InsertAsync(connection,
            Upload("cafe", "Café Résumé", "Recorded in Zürich", day: 1),
            Upload("greek", "ΑΒΓΔ Ελληνικά", day: 2),
            Upload("cyrillic", "ПРИМЕР Видео", day: 3),
            Upload("cooking", "Cooking pasta", day: 4));

        Assert.Equal(new[] { "cafe" }, await IdsAsync(connection, "CAFÉ RÉSUMÉ"));
        Assert.Equal(new[] { "cafe" }, await IdsAsync(connection, "  zÜRICH  "));
        Assert.Equal(new[] { "greek" }, await IdsAsync(connection, "ΑΒΓΔ"));
        Assert.Equal(new[] { "cyrillic" }, await IdsAsync(connection, "пример"));
        Assert.Empty(await IdsAsync(connection, "ΑΒΓΔΕ"));

        await InsertAsync(connection,
            Upload("tutorial-1", "Tutorial part 1", day: 10),
            Upload("tutorial-2", "tutorial part 2", day: 11),
            Upload("tutorial-3", "TUTORIAL part 3", day: 12),
            Upload("tutorial-4", "Tutorial part 4", day: 13),
            Upload("tutorial-5", "Tutorial part 5", day: 14));

        var firstPage = await SearchAsync(connection, "TUTORIAL", pageNumber: 1, pageSize: 2);
        var secondPage = await SearchAsync(connection, "TUTORIAL", pageNumber: 2, pageSize: 2);
        var lastPage = await SearchAsync(connection, "TUTORIAL", pageNumber: 3, pageSize: 2);
        var pastLastPage = await SearchAsync(connection, "TUTORIAL", pageNumber: 4, pageSize: 2);

        Assert.Equal(new[] { "tutorial-5", "tutorial-4" }, firstPage.Items.Select(project => project.Id));
        Assert.Equal(new[] { "tutorial-3", "tutorial-2" }, secondPage.Items.Select(project => project.Id));
        Assert.Equal(new[] { "tutorial-1" }, lastPage.Items.Select(project => project.Id));
        Assert.Empty(pastLastPage.Items);
        Assert.All(new[] { firstPage, secondPage, lastPage, pastLastPage }, page => Assert.Equal(5, page.Total));
        Assert.Equal(3, lastPage.PageCount);
    }

    [Fact]
    public async Task Hidden_archived_and_unfinished_uploads_never_appear_and_wildcards_match_literally()
    {
        await Migrations.ApplyAsync(_database, CancellationToken.None);
        await using var connection = await _database.OpenTunedAsync(CancellationToken.None);
        await InsertAsync(connection,
            Upload("visible-percent", "Launch 100% complete", day: 1),
            Upload("visible-underscore", "snake_case tutorial", day: 2),
            Upload("visible-plain", "Plain title", day: 3),
            Upload("visible-backslash", @"C:\videos", day: 4),
            Upload("hidden", "Hidden 100% clip", day: 5, isHidden: true),
            Upload("archived", "Archived 100% clip", day: 6, archivedAt: Epoch.AddDays(7)),
            Upload("uploading", "Uploading 100% clip", day: 7, uploadStatus: "uploading"),
            Upload("failed", "Failed 100% clip", day: 8, uploadStatus: "failed"));

        Assert.Equal(
            new[] { "visible-backslash", "visible-plain", "visible-underscore", "visible-percent" },
            await IdsAsync(connection, null));
        Assert.Equal(new[] { "visible-percent" }, await IdsAsync(connection, "100%"));
        Assert.Equal(new[] { "visible-percent" }, await IdsAsync(connection, "%"));
        Assert.Equal(new[] { "visible-underscore" }, await IdsAsync(connection, "_"));
        Assert.Equal(new[] { "visible-backslash" }, await IdsAsync(connection, @"\"));
        Assert.Empty(await IdsAsync(connection, "clip"));
    }

    private static Project Upload(
        string id,
        string title,
        string description = "",
        int day = 1,
        bool isHidden = false,
        string uploadStatus = "done",
        DateTimeOffset? archivedAt = null) => new()
    {
        Id = id,
        Title = title,
        Description = description,
        IsHidden = isHidden,
        UploadStatus = uploadStatus,
        ArchivedAt = archivedAt,
        CreatedAt = Epoch.AddDays(day),
        UpdatedAt = Epoch.AddDays(day),
    };

    private static async Task InsertAsync(SqliteConnection connection, params Project[] projects)
    {
        await using var transaction = await connection.BeginSqliteTransactionAsync(CancellationToken.None);
        foreach (var project in projects)
        {
            await ProjectRows.InsertAsync(connection, transaction, project, "native", CancellationToken.None);
        }

        await transaction.CommitAsync(CancellationToken.None);
    }

    private static Task<Page<Project>> SearchAsync(SqliteConnection connection, string? search, int pageNumber = 1, int pageSize = 24) =>
        ProjectListing.ListAsync(
            connection,
            new ProjectQuery { Search = search, PageNumber = pageNumber, PageSize = pageSize },
            CancellationToken.None);

    private static async Task<string[]> IdsAsync(SqliteConnection connection, string? search)
    {
        var page = await SearchAsync(connection, search);
        return page.Items.Select(project => project.Id).ToArray();
    }
}
