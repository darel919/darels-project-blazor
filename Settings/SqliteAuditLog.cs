using dpOnDotnet.Data;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Settings;

public sealed class SqliteAuditLog(Database database, TimeProvider clock) : IAuditLog
{
    private const int MaxLimit = 200;

    private const string InsertSql = """
        INSERT INTO audit_log (at, actor, action, target, outcome, detail, search_text)
        VALUES (@at, @actor, @action, @target, @outcome, @detail, @searchText)
        """;

    public async Task WriteAsync(string actor, string action, string target, string outcome, string? detail, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await InsertAsync(connection, clock.GetUtcNow(), new AuditEvent(actor, action, target, outcome, detail), ct);
    }

    public async Task<IReadOnlyList<AuditEntry>> SearchAsync(string? text, int limit, int offset, CancellationToken ct)
    {
        var term = text?.Trim().ToLowerInvariant();
        var where = string.IsNullOrEmpty(term) ? string.Empty : $"WHERE search_text LIKE @search {SqliteLike.EscapeClause}";
        await using var connection = await database.OpenTunedAsync(ct);
        await using var command = connection.Command($"""
            SELECT id, at, actor, action, target, outcome, detail FROM audit_log {where}
            ORDER BY id DESC LIMIT @limit OFFSET @offset
            """);
        if (!string.IsNullOrEmpty(term))
        {
            command.Parameters.Bind("@search", SqliteLike.Contains(term));
        }

        command.Parameters.Bind("@limit", Math.Clamp(limit, 1, MaxLimit));
        command.Parameters.Bind("@offset", Math.Max(0, offset));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var entries = new List<AuditEntry>();
        while (await reader.ReadAsync(ct))
        {
            entries.Add(new AuditEntry(
                reader.GetInt64(0),
                SqliteTime.Parse(reader.GetString(1)),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6)));
        }

        return entries;
    }

    internal static async Task InsertAsync(SqliteConnection connection, DateTimeOffset at, AuditEvent entry, CancellationToken ct)
    {
        await using var command = connection.Command(InsertSql);
        command.Parameters.Bind("@at", SqliteTime.Format(at));
        command.Parameters.Bind("@actor", entry.Actor);
        command.Parameters.Bind("@action", entry.Action);
        command.Parameters.Bind("@target", entry.Target);
        command.Parameters.Bind("@outcome", entry.Outcome);
        command.Parameters.Bind("@detail", entry.Detail);
        command.Parameters.Bind("@searchText", $"{entry.Actor} {entry.Action} {entry.Target} {entry.Outcome} {entry.Detail}".ToLowerInvariant());
        await command.ExecuteNonQueryAsync(ct);
    }
}

internal sealed record AuditEvent(string Actor, string Action, string Target, string Outcome, string? Detail);
