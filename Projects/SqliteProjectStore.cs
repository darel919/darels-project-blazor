using System.Globalization;
using dpOnDotnet.Data;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Projects;

public sealed class SqliteProjectStore(Database database, TimeProvider clock) : IProjectStore
{
    private const string SetAssetSql = """
        UPDATE projects
        SET asset_version = @assetVersion, duration_seconds = @durationSeconds, width = @width, height = @height,
            updated_at = @now, version = version + 1
        WHERE id = @id
        """;

    private const string SetUploadStatusSql = """
        UPDATE projects SET upload_status = @status, updated_at = @now, version = version + 1 WHERE id = @id
        """;

    private const string ArchiveSql = """
        UPDATE projects SET archived_at = @now, updated_at = @now, version = version + 1
        WHERE id = @id AND version = @expectedVersion
        """;

    private const string IncrementViewsSql = "UPDATE projects SET total_views = total_views + 1 WHERE id = @id";

    public async Task<Page<Project>> ListAsync(ProjectQuery query, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        return await ProjectListing.ListAsync(connection, query, ct);
    }

    public async Task<Project?> FindAsync(string id, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        return await ProjectRows.FindAsync(connection, null, id, ct);
    }

    public async Task<Project?> FindByYouTubeIdAsync(string youTubeId, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        var sql = ProjectRows.SelectSql("WHERE youtube_id = @youtubeId ORDER BY created_at, id LIMIT 1");
        var matches = await ProjectListing.ReadAllAsync(connection, sql, [("@youtubeId", youTubeId)], ct);
        return matches.FirstOrDefault();
    }

    public async Task<bool> IsPubliclyVisibleAsync(string projectId, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var command = connection.Command(
            $"SELECT EXISTS (SELECT 1 FROM projects WHERE id = @id AND {ProjectRows.PublicPredicate})");
        command.Parameters.Bind("@id", projectId);
        return Convert.ToInt64(await command.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture) != 0;
    }

    public async Task<IReadOnlyList<Project>> ListPublicForSitemapAsync(CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        var sql = ProjectRows.SelectSql($"WHERE {ProjectRows.PublicPredicate} ORDER BY updated_at DESC, id");
        return await ProjectListing.ReadAllAsync(connection, sql, [], ct);
    }

    public async Task<Project> CreateAsync(Project project, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var transaction = await connection.BeginSqliteTransactionAsync(ct);
        try
        {
            await ProjectRows.InsertAsync(connection, transaction, project, "native", ct);
        }
        catch (SqliteException exception) when (SqliteErrors.IsUniqueViolation(exception))
        {
            throw new ConflictException($"Project {project.Id} already exists.");
        }

        await transaction.CommitAsync(ct);
        return await ProjectRows.FindAsync(connection, null, project.Id, ct)
            ?? throw new InvalidOperationException($"Project {project.Id} was not found after insert.");
    }

    public async Task<Project> UpdateAsync(Project project, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var transaction = await connection.BeginSqliteTransactionAsync(ct);
        if (await ProjectRows.UpdateAsync(connection, transaction, project, ct) == 0)
        {
            throw await VersionMismatchAsync(connection, transaction, project.Id, ct);
        }

        await transaction.CommitAsync(ct);
        return await ProjectRows.FindAsync(connection, null, project.Id, ct)
            ?? throw new KeyNotFoundException($"Project {project.Id} was not found after update.");
    }

    public async Task SetAssetAsync(string id, int assetVersion, double? durationSeconds, int? width, int? height, CancellationToken ct)
    {
        var rows = await ExecuteAsync(SetAssetSql,
            [("@id", id), ("@assetVersion", assetVersion), ("@durationSeconds", durationSeconds), ("@width", width), ("@height", height), ("@now", Now())], ct);
        RequireRow(rows, id);
    }

    public async Task SetUploadStatusAsync(string id, string status, CancellationToken ct)
    {
        var rows = await ExecuteAsync(SetUploadStatusSql, [("@id", id), ("@status", status), ("@now", Now())], ct);
        RequireRow(rows, id);
    }

    public async Task ArchiveAsync(string id, int expectedVersion, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var command = connection.Command(ArchiveSql);
        command.Parameters.Bind("@id", id);
        command.Parameters.Bind("@expectedVersion", expectedVersion);
        command.Parameters.Bind("@now", Now());
        if (await command.ExecuteNonQueryAsync(ct) == 0)
        {
            throw await VersionMismatchAsync(connection, null, id, ct);
        }
    }

    public async Task IncrementViewsAsync(string id, CancellationToken ct)
    {
        var rows = await ExecuteAsync(IncrementViewsSql, [("@id", id)], ct);
        RequireRow(rows, id);
    }

    private string Now() => SqliteTime.Format(clock.GetUtcNow());

    private async Task<int> ExecuteAsync(string sql, IEnumerable<(string Name, object? Value)> parameters, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var command = connection.Command(sql);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.Bind(name, value);
        }

        return await command.ExecuteNonQueryAsync(ct);
    }

    private static void RequireRow(int rows, string id)
    {
        if (rows == 0)
        {
            throw new KeyNotFoundException($"Project {id} was not found.");
        }
    }

    private static async Task<Exception> VersionMismatchAsync(SqliteConnection connection, SqliteTransaction? transaction, string id, CancellationToken ct)
    {
        var exists = await ProjectRows.FindVersionAsync(connection, transaction, id, ct) is not null;
        return StaleWrite.For("Project", id, exists);
    }
}
