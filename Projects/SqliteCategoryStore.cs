using dpOnDotnet.Data;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Projects;

public sealed class SqliteCategoryStore(Database database, TimeProvider clock) : ICategoryStore
{
    private const string ReorderSql = """
        UPDATE categories SET sort_order = @sortOrder, updated_at = @now, version = version + 1 WHERE id = @id
        """;

    private const string DeleteSql = "DELETE FROM categories WHERE id = @id AND version = @expectedVersion";

    public async Task<IReadOnlyList<Category>> ListAsync(bool includeHidden, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        var filter = includeHidden ? string.Empty : "WHERE is_hidden = 0";
        await using var command = connection.Command(CategoryRows.SelectSql($"{filter} ORDER BY sort_order, title, id"));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var categories = new List<Category>();
        while (await reader.ReadAsync(ct))
        {
            categories.Add(CategoryRows.Read(reader));
        }

        return categories;
    }

    public async Task<Category?> FindAsync(string id, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        return await CategoryRows.FindAsync(connection, null, id, ct);
    }

    public async Task<Category> CreateAsync(Category category, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var transaction = await connection.BeginSqliteTransactionAsync(ct);
        try
        {
            await CategoryRows.InsertAsync(connection, transaction, category, "native", ct);
        }
        catch (SqliteException exception) when (SqliteErrors.IsUniqueViolation(exception))
        {
            throw new ConflictException($"Category {category.Id} already exists.");
        }

        await transaction.CommitAsync(ct);
        return await CategoryRows.FindAsync(connection, null, category.Id, ct)
            ?? throw new InvalidOperationException($"Category {category.Id} was not found after insert.");
    }

    public async Task<Category> UpdateAsync(Category category, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var transaction = await connection.BeginSqliteTransactionAsync(ct);
        if (await CategoryRows.UpdateAsync(connection, transaction, category, ct) == 0)
        {
            throw await VersionMismatchAsync(connection, transaction, category.Id, ct);
        }

        await transaction.CommitAsync(ct);
        return await CategoryRows.FindAsync(connection, null, category.Id, ct)
            ?? throw new KeyNotFoundException($"Category {category.Id} was not found after update.");
    }

    public async Task ReorderAsync(IReadOnlyList<string> orderedIds, CancellationToken ct)
    {
        if (orderedIds.Distinct(StringComparer.Ordinal).Count() != orderedIds.Count)
        {
            throw new ArgumentException("Category ids must be unique.", nameof(orderedIds));
        }

        await using var connection = await database.OpenTunedAsync(ct);
        await using var transaction = await connection.BeginSqliteTransactionAsync(ct);
        var now = SqliteTime.Format(clock.GetUtcNow());
        await using var command = connection.Command(ReorderSql, transaction);
        var idParameter = command.Parameters.Bind("@id", null);
        var orderParameter = command.Parameters.Bind("@sortOrder", null);
        command.Parameters.Bind("@now", now);
        for (var order = 0; order < orderedIds.Count; order++)
        {
            idParameter.Value = orderedIds[order];
            orderParameter.Value = order;
            if (await command.ExecuteNonQueryAsync(ct) == 0)
            {
                throw new KeyNotFoundException($"Category {orderedIds[order]} was not found.");
            }
        }

        await transaction.CommitAsync(ct);
    }

    public async Task DeleteAsync(string id, int expectedVersion, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var command = connection.Command(DeleteSql);
        command.Parameters.Bind("@id", id);
        command.Parameters.Bind("@expectedVersion", expectedVersion);
        if (await command.ExecuteNonQueryAsync(ct) == 0)
        {
            throw await VersionMismatchAsync(connection, null, id, ct);
        }
    }

    private static async Task<Exception> VersionMismatchAsync(SqliteConnection connection, SqliteTransaction? transaction, string id, CancellationToken ct)
    {
        var exists = await CategoryRows.FindVersionAsync(connection, transaction, id, ct) is not null;
        return StaleWrite.For("Category", id, exists);
    }
}
