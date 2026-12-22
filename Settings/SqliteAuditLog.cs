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

    public async Task<IReadOnlyList<AuditEntry>> SearchAsync(AuditFilter filter, int limit, int offset, CancellationToken ct)
    {
        var (where, parameters) = Conditions(filter);
        await using var connection = await database.OpenTunedAsync(ct);
        await using var command = connection.Command($"""
            SELECT id, at, actor, action, target, outcome, detail FROM audit_log {where}
            ORDER BY id DESC LIMIT @limit OFFSET @offset
            """);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.Bind(name, value);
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

    public async Task<IReadOnlyList<string>> OutcomesAsync(CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var command = connection.Command("SELECT DISTINCT outcome FROM audit_log ORDER BY outcome");
        await using var reader = await command.ExecuteReaderAsync(ct);
        var outcomes = new List<string>();
        while (await reader.ReadAsync(ct))
        {
            outcomes.Add(reader.GetString(0));
        }

        return outcomes;
    }

    private static (string Where, List<(string Name, string Value)> Parameters) Conditions(AuditFilter filter)
    {
        var clauses = new List<string>();
        var parameters = new List<(string, string)>();
        void Add(string clause, string name, string value)
        {
            clauses.Add(clause);
            parameters.Add((name, value));
        }

        if (filter.Text?.Trim().ToLowerInvariant() is { Length: > 0 } term)
        {
            Add($"search_text LIKE @search {SqliteLike.EscapeClause}", "@search", SqliteLike.Contains(term));
        }

        if (!string.IsNullOrEmpty(filter.Outcome))
        {
            Add("outcome = @outcome", "@outcome", filter.Outcome);
        }

        if (filter.From is { } from)
        {
            Add("at >= @from", "@from", SqliteTime.Format(StartOf(from)));
        }

        if (filter.To is { } to && to < DateOnly.MaxValue)
        {
            Add("at < @until", "@until", SqliteTime.Format(StartOf(to.AddDays(1))));
        }

        return (clauses.Count == 0 ? string.Empty : "WHERE " + string.Join(" AND ", clauses), parameters);
    }

    private static DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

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
