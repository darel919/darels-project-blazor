using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Data;

public sealed record Migration(int Version, string Sql, Func<SqliteConnection, CancellationToken, Task>? Seed = null);

public static class Migrations
{
    public static async Task ApplyAsync(Database database, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await EnableWalAsync(connection, ct);
        await ExecuteRawAsync(connection, "BEGIN IMMEDIATE", ct);
        var committed = false;
        try
        {
            var current = await ReadVersionAsync(connection, ct);
            if (current > MigrationScripts.All.Max(migration => migration.Version))
            {
                throw new InvalidOperationException($"The database is at version {current}, which is newer than this app supports.");
            }

            foreach (var migration in MigrationScripts.All.Where(migration => migration.Version > current).OrderBy(migration => migration.Version))
            {
                await ApplyOneAsync(connection, migration, ct);
            }

            await ExecuteRawAsync(connection, "COMMIT", ct);
            committed = true;
        }
        finally
        {
            if (!committed)
            {
                await ExecuteRawAsync(connection, "ROLLBACK", CancellationToken.None);
            }
        }
    }

    private static async Task EnableWalAsync(SqliteConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command("PRAGMA journal_mode = WAL;");
        await command.ExecuteScalarAsync(ct);
    }

    private static async Task<int> ReadVersionAsync(SqliteConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command("PRAGMA user_version;");
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task ApplyOneAsync(SqliteConnection connection, Migration migration, CancellationToken ct)
    {
        await ExecuteRawAsync(connection, migration.Sql, ct);
        if (migration.Seed is not null)
        {
            await migration.Seed(connection, ct);
        }

        await ExecuteRawAsync(connection, $"PRAGMA user_version = {migration.Version};", ct);
    }

    private static async Task ExecuteRawAsync(SqliteConnection connection, string sql, CancellationToken ct)
    {
        await using var command = connection.Command(sql);
        await command.ExecuteNonQueryAsync(ct);
    }
}
