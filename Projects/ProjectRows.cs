using dpOnDotnet.Data;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Projects;

public static class ProjectRows
{
    public const string PublicPredicate = """
        projects.is_hidden = 0 AND projects.archived_at IS NULL AND projects.upload_status = 'done'
        AND NOT EXISTS (SELECT 1 FROM project_categories pc JOIN categories c ON c.id = pc.category_id
                        WHERE pc.project_id = projects.id AND c.is_hidden = 1)
        """;

    private const string SelectColumns = """
        id, title, description, creator, source, youtube_id, youtube_json, is_hidden, total_views, upload_status,
        created_at, updated_at, extra_json, version, asset_version, duration_seconds, width, height, archived_at
        """;

    private const string InsertSql = """
        INSERT INTO projects (id, title, description, creator, source, youtube_id, youtube_json, is_hidden, total_views,
            upload_status, created_at, updated_at, extra_json, version, asset_version, duration_seconds, width, height,
            archived_at, origin, search_text)
        VALUES (@id, @title, @description, @creator, @source, @youtubeId, @youtubeJson, @isHidden, @totalViews,
            @uploadStatus, @createdAt, @updatedAt, @extraJson, @version, @assetVersion, @durationSeconds, @width, @height,
            @archivedAt, @origin, @searchText)
        """;

    private const string UpdateSql = """
        UPDATE projects
        SET title = @title, description = @description, creator = @creator, source = @source, youtube_id = @youtubeId,
            youtube_json = @youtubeJson, is_hidden = @isHidden, created_at = @createdAt, updated_at = @updatedAt,
            extra_json = @extraJson, search_text = @searchText, version = version + 1
        WHERE id = @id AND version = @expectedVersion
        """;

    private const string ImportUpdateSql = """
        UPDATE projects
        SET title = @title, description = @description, creator = @creator, source = @source, youtube_id = @youtubeId,
            youtube_json = @youtubeJson, is_hidden = @isHidden, total_views = MAX(total_views, @totalViews), upload_status = @uploadStatus,
            created_at = @createdAt, updated_at = @updatedAt, extra_json = @extraJson, search_text = @searchText
        WHERE id = @id AND version = 1 AND origin = 'pocketbase'
        """;

    public static string SearchText(Project project) =>
        $"{project.Title.ToLowerInvariant()}\n{project.Description.ToLowerInvariant()}";

    public static string SelectSql(string whereClause = "") =>
        $"SELECT {SelectColumns} FROM projects {whereClause}";

    public static Project Read(SqliteDataReader reader) => new()
    {
        Id = reader.GetString(0),
        Title = reader.GetString(1),
        Description = reader.GetString(2),
        Creator = reader.GetString(3),
        Source = reader.GetString(4),
        YouTubeId = NullableString(reader, 5),
        YouTubeJson = NullableString(reader, 6),
        IsHidden = reader.GetInt64(7) != 0,
        TotalViews = reader.GetInt64(8),
        UploadStatus = reader.GetString(9),
        CreatedAt = SqliteTime.Parse(reader.GetString(10)),
        UpdatedAt = SqliteTime.Parse(reader.GetString(11)),
        ExtraJson = NullableString(reader, 12),
        Version = reader.GetInt32(13),
        AssetVersion = NullableInt(reader, 14),
        DurationSeconds = reader.IsDBNull(15) ? null : reader.GetDouble(15),
        Width = NullableInt(reader, 16),
        Height = NullableInt(reader, 17),
        ArchivedAt = SqliteTime.ParseNullable(NullableString(reader, 18)),
    };

    public static async Task<Project?> FindAsync(SqliteConnection connection, SqliteTransaction? transaction, string id, CancellationToken ct)
    {
        var project = await ReadOneAsync(connection, transaction, id, ct);
        return project is null
            ? null
            : project with { CategoryIds = await LoadCategoryIdsAsync(connection, transaction, id, ct) };
    }

    private static async Task<Project?> ReadOneAsync(SqliteConnection connection, SqliteTransaction? transaction, string id, CancellationToken ct)
    {
        await using var command = connection.Command(SelectSql("WHERE id = @id"), transaction);
        command.Parameters.Bind("@id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    public static async Task<int?> FindVersionAsync(SqliteConnection connection, SqliteTransaction? transaction, string id, CancellationToken ct)
    {
        await using var command = connection.Command("SELECT version FROM projects WHERE id = @id", transaction);
        command.Parameters.Bind("@id", id);
        return await command.ExecuteScalarAsync(ct) is long version ? (int)version : null;
    }

    public static async Task InsertAsync(SqliteConnection connection, SqliteTransaction transaction, Project project, string origin, CancellationToken ct)
    {
        await using var command = connection.Command(InsertSql, transaction);
        BindCore(command, project);
        command.Parameters.Bind("@origin", origin);
        await command.ExecuteNonQueryAsync(ct);
        await ReplaceCategoriesAsync(connection, transaction, project.Id, project.CategoryIds, ct);
    }

    public static async Task<int> UpdateAsync(SqliteConnection connection, SqliteTransaction transaction, Project project, CancellationToken ct)
    {
        await using var command = connection.Command(UpdateSql, transaction);
        BindCore(command, project);
        command.Parameters.Bind("@expectedVersion", project.Version);
        var rows = await command.ExecuteNonQueryAsync(ct);
        if (rows == 1)
        {
            await ReplaceCategoriesAsync(connection, transaction, project.Id, project.CategoryIds, ct);
        }

        return rows;
    }

    public static async Task<int> ReplaceImportedAsync(SqliteConnection connection, SqliteTransaction transaction, Project project, CancellationToken ct)
    {
        await using var command = connection.Command(ImportUpdateSql, transaction);
        BindCore(command, project);
        var rows = await command.ExecuteNonQueryAsync(ct);
        if (rows == 1)
        {
            await ReplaceCategoriesAsync(connection, transaction, project.Id, project.CategoryIds, ct);
        }

        return rows;
    }

    public static async Task<IReadOnlyList<string>> LoadCategoryIdsAsync(SqliteConnection connection, SqliteTransaction? transaction, string projectId, CancellationToken ct)
    {
        await using var command = connection.Command(
            "SELECT category_id FROM project_categories WHERE project_id = @id ORDER BY position", transaction);
        command.Parameters.Bind("@id", projectId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var ids = new List<string>();
        while (await reader.ReadAsync(ct))
        {
            ids.Add(reader.GetString(0));
        }

        return ids;
    }

    public static async Task<IReadOnlyList<Project>> HydrateCategoriesAsync(SqliteConnection connection, SqliteTransaction? transaction, IReadOnlyList<Project> projects, CancellationToken ct)
    {
        if (projects.Count == 0)
        {
            return projects;
        }

        var ids = projects.Select(project => project.Id).ToArray();
        await using var command = connection.Command("""
            SELECT project_id, category_id FROM project_categories
            WHERE project_id IN (SELECT value FROM json_each(@ids))
            ORDER BY project_id, position
            """, transaction);
        command.Parameters.Bind("@ids", JsonColumns.Serialize(ids));
        var byProject = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var projectId = reader.GetString(0);
            if (!byProject.TryGetValue(projectId, out var categories))
            {
                byProject[projectId] = categories = [];
            }

            categories.Add(reader.GetString(1));
        }

        return projects
            .Select(project => project with { CategoryIds = byProject.GetValueOrDefault(project.Id) ?? [] })
            .ToList();
    }

    private static async Task ReplaceCategoriesAsync(SqliteConnection connection, SqliteTransaction transaction, string projectId, IReadOnlyList<string> categoryIds, CancellationToken ct)
    {
        await using (var delete = connection.Command("DELETE FROM project_categories WHERE project_id = @id", transaction))
        {
            delete.Parameters.Bind("@id", projectId);
            await delete.ExecuteNonQueryAsync(ct);
        }

        await using var insert = connection.Command(
            "INSERT INTO project_categories (project_id, category_id, position) VALUES (@projectId, @categoryId, @position)", transaction);
        insert.Parameters.Bind("@projectId", projectId);
        var categoryParameter = insert.Parameters.Bind("@categoryId", null);
        var positionParameter = insert.Parameters.Bind("@position", null);
        for (var position = 0; position < categoryIds.Count; position++)
        {
            categoryParameter.Value = categoryIds[position];
            positionParameter.Value = position;
            await insert.ExecuteNonQueryAsync(ct);
        }
    }

    private static void BindCore(SqliteCommand command, Project project)
    {
        var parameters = command.Parameters;
        parameters.Bind("@id", project.Id);
        parameters.Bind("@title", project.Title);
        parameters.Bind("@description", project.Description);
        parameters.Bind("@creator", project.Creator);
        parameters.Bind("@source", project.Source);
        parameters.Bind("@youtubeId", project.YouTubeId);
        parameters.Bind("@youtubeJson", project.YouTubeJson);
        parameters.Bind("@isHidden", project.IsHidden ? 1 : 0);
        parameters.Bind("@totalViews", project.TotalViews);
        parameters.Bind("@uploadStatus", project.UploadStatus);
        parameters.Bind("@createdAt", SqliteTime.Format(project.CreatedAt));
        parameters.Bind("@updatedAt", SqliteTime.Format(project.UpdatedAt));
        parameters.Bind("@extraJson", project.ExtraJson);
        parameters.Bind("@version", project.Version);
        parameters.Bind("@assetVersion", project.AssetVersion);
        parameters.Bind("@durationSeconds", project.DurationSeconds);
        parameters.Bind("@width", project.Width);
        parameters.Bind("@height", project.Height);
        parameters.Bind("@archivedAt", SqliteTime.FormatNullable(project.ArchivedAt));
        parameters.Bind("@searchText", SearchText(project));
    }

    private static string? NullableString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static int? NullableInt(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
}
