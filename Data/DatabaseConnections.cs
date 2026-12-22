using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Data;

public static class DatabaseConnections
{
    private const int BusyTimeoutMilliseconds = 15_000;

    public static async Task<SqliteConnection> OpenTunedAsync(this Database database, CancellationToken ct)
    {
        var connection = await database.OpenAsync(ct);
        try
        {
            await using var command = connection.Command($"PRAGMA busy_timeout = {BusyTimeoutMilliseconds}; PRAGMA foreign_keys = ON;");
            await command.ExecuteNonQueryAsync(ct);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public static async Task<SqliteTransaction> BeginSqliteTransactionAsync(this SqliteConnection connection, CancellationToken ct) =>
        (SqliteTransaction)await connection.BeginTransactionAsync(ct);

    public static async Task<T> WriteImmediateAsync<T>(this SqliteConnection connection, Func<Task<T>> work, CancellationToken ct)
    {
        await using (var begin = connection.Command("BEGIN IMMEDIATE"))
        {
            await begin.ExecuteNonQueryAsync(ct);
        }

        try
        {
            var result = await work();
            await using (var commit = connection.Command("COMMIT"))
            {
                await commit.ExecuteNonQueryAsync(ct);
            }

            return result;
        }
        catch
        {
            await using var rollback = connection.Command("ROLLBACK");
            await rollback.ExecuteNonQueryAsync(CancellationToken.None);
            throw;
        }
    }
}
