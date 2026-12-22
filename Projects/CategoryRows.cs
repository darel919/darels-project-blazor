using dpOnDotnet.Data;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Projects;

public static class CategoryRows
{
    private const string SelectColumns = """
        id, title, description, is_hidden, is_exclusive, sort_order, created_at, updated_at, extra_json, version
        """;

    private const string InsertSql = """
        INSERT INTO categories (id, title, description, is_hidden, is_exclusive, sort_order, created_at, updated_at, extra_json,
            version, origin)
        VALUES (@id, @title, @description, @isHidden, @isExclusive, @sortOrder, @createdAt, @updatedAt, @extraJson,
            @version, @origin)
        """;

    private const string UpdateSql = """
        UPDATE categories
        SET title = @title, description = @description, is_hidden = @isHidden, is_exclusive = @isExclusive,
            sort_order = @sortOrder, updated_at = @updatedAt, extra_json = @extraJson, version = version + 1
        WHERE id = @id AND version = @expectedVersion
        """;

    private const string ImportUpdateSql = """
        UPDATE categories
        SET title = @title, description = @description, is_hidden = @isHidden, is_exclusive = @isExclusive,
            sort_order = @sortOrder, created_at = @createdAt, updated_at = @updatedAt, extra_json = @extraJson
        WHERE id = @id AND version = 1 AND origin = 'pocketbase'
        """;

    public static string SelectSql(string tail = "") => $"SELECT {SelectColumns} FROM categories {tail}";

    public static Category Read(SqliteDataReader reader) => new()
    {
        Id = reader.GetString(0),
        Title = reader.GetString(1),
        Description = reader.GetString(2),
        IsHidden = reader.GetInt64(3) != 0,
        IsExclusive = reader.GetInt64(4) != 0,
        SortOrder = reader.GetInt32(5),
        CreatedAt = SqliteTime.Parse(reader.GetString(6)),
        UpdatedAt = SqliteTime.Parse(reader.GetString(7)),
        ExtraJson = reader.IsDBNull(8) ? null : reader.GetString(8),
        Version = reader.GetInt32(9),
    };

    public static async Task<Category?> FindAsync(SqliteConnection connection, SqliteTransaction? transaction, string id, CancellationToken ct)
    {
        await using var command = connection.Command(SelectSql("WHERE id = @id"), transaction);
        command.Parameters.Bind("@id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    public static async Task<int?> FindVersionAsync(SqliteConnection connection, SqliteTransaction? transaction, string id, CancellationToken ct)
    {
        await using var command = connection.Command("SELECT version FROM categories WHERE id = @id", transaction);
        command.Parameters.Bind("@id", id);
        return await command.ExecuteScalarAsync(ct) is long version ? (int)version : null;
    }

    public static async Task<int> InsertAsync(SqliteConnection connection, SqliteTransaction transaction, Category category, string origin, CancellationToken ct)
    {
        await using var command = connection.Command(InsertSql, transaction);
        BindCore(command, category);
        command.Parameters.Bind("@origin", origin);
        return await command.ExecuteNonQueryAsync(ct);
    }

    public static async Task<int> UpdateAsync(SqliteConnection connection, SqliteTransaction transaction, Category category, CancellationToken ct)
    {
        await using var command = connection.Command(UpdateSql, transaction);
        BindCore(command, category);
        command.Parameters.Bind("@expectedVersion", category.Version);
        return await command.ExecuteNonQueryAsync(ct);
    }

    public static async Task<int> ReplaceImportedAsync(SqliteConnection connection, SqliteTransaction transaction, Category category, CancellationToken ct)
    {
        await using var command = connection.Command(ImportUpdateSql, transaction);
        BindCore(command, category);
        return await command.ExecuteNonQueryAsync(ct);
    }

    private static void BindCore(SqliteCommand command, Category category)
    {
        var parameters = command.Parameters;
        parameters.Bind("@id", category.Id);
        parameters.Bind("@title", category.Title);
        parameters.Bind("@description", category.Description);
        parameters.Bind("@isHidden", category.IsHidden ? 1 : 0);
        parameters.Bind("@isExclusive", category.IsExclusive ? 1 : 0);
        parameters.Bind("@sortOrder", category.SortOrder);
        parameters.Bind("@createdAt", SqliteTime.Format(category.CreatedAt));
        parameters.Bind("@updatedAt", SqliteTime.Format(category.UpdatedAt));
        parameters.Bind("@extraJson", category.ExtraJson);
        parameters.Bind("@version", category.Version);
    }
}
