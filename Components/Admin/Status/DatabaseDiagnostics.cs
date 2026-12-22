using dpOnDotnet.Data;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Components.Admin.Status;

public sealed record DatabaseReport(long? SizeBytes, IReadOnlyList<string> IntegrityLines, string? Failure)
{
    public bool Healthy => Failure is null && IntegrityLines is ["ok"];
}

public static class DatabaseDiagnostics
{
    public static async Task<DatabaseReport> ReadAsync(Database database, CancellationToken ct)
    {
        var path = database.DatabasePath;
        if (!File.Exists(path))
        {
            return new DatabaseReport(null, [], "The database file does not exist yet.");
        }

        var size = FileSize(path) + (FileSize(path + "-wal") ?? 0);
        try
        {
            return new DatabaseReport(size, await QuickCheckAsync(database, ct), null);
        }
        catch (SqliteException exception)
        {
            return new DatabaseReport(size, [], $"The database could not be checked (SQLite error {exception.SqliteErrorCode}).");
        }
    }

    private static long? FileSize(string path) => File.Exists(path) ? new FileInfo(path).Length : null;

    private static async Task<IReadOnlyList<string>> QuickCheckAsync(Database database, CancellationToken ct)
    {
        await using var connection = await database.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA quick_check;";
        await using var reader = await command.ExecuteReaderAsync(ct);
        var lines = new List<string>();
        while (await reader.ReadAsync(ct))
        {
            lines.Add(reader.GetString(0));
        }

        return lines;
    }
}
