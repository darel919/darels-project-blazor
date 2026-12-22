using dpOnDotnet.Data;
using Microsoft.Data.Sqlite;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class RecordDateMigrationTests
{
    [Fact]
    public void Legacy_recorded_dates_move_to_created_at_and_unparseable_rows_are_left_alone()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        Execute(connection, Script(1));
        InsertProject(connection, "dated", "2023-05-17T23:30:00-05:00", "2020-01-01T00:00:00.0000000Z");
        InsertProject(connection, "undated", null, "2020-02-01T00:00:00.0000000Z", "{\"other\":1}");
        InsertProject(connection, "malformed", "17/05/2023", "2020-03-01T00:00:00.0000000Z");

        Execute(connection, Script(4));

        Assert.Equal("2023-05-17T00:00:00.0000000Z", CreatedAt(connection, "dated"));
        Assert.Null(RecordedAt(connection, "dated"));
        Assert.Equal("2020-02-01T00:00:00.0000000Z", CreatedAt(connection, "undated"));
        Assert.Equal(1, Convert.ToInt32(Scalar(connection, "SELECT json_extract(extra_json, '$.other') FROM projects WHERE id = 'undated'")));
        Assert.Equal("2020-03-01T00:00:00.0000000Z", CreatedAt(connection, "malformed"));
        Assert.Equal("17/05/2023", RecordedAt(connection, "malformed"));
    }

    private static string Script(int version) =>
        MigrationScripts.All.Single(migration => migration.Version == version).Sql;

    private static void InsertProject(SqliteConnection connection, string id, string? recordedAt, string createdAt, string? extraJson = null)
    {
        var extra = extraJson ?? (recordedAt is null ? null : $"{{\"recordedAt\":\"{recordedAt}\"}}");
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO projects (id, title, source, created_at, updated_at, extra_json)
            VALUES (@id, @id, 'selfhost', @createdAt, @createdAt, @extra);
            """;
        command.Parameters.AddWithValue("@id", id);
        command.Parameters.AddWithValue("@createdAt", createdAt);
        command.Parameters.AddWithValue("@extra", (object?)extra ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    private static string? CreatedAt(SqliteConnection connection, string id) =>
        Scalar(connection, $"SELECT created_at FROM projects WHERE id = '{id}'") as string;

    private static string? RecordedAt(SqliteConnection connection, string id) =>
        Scalar(connection, $"SELECT json_extract(extra_json, '$.recordedAt') FROM projects WHERE id = '{id}'") as string;

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = command.ExecuteScalar();
        return value is DBNull ? null : value;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
