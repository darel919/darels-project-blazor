using System.Text.Json.Nodes;
using dpOnDotnet.Data;
using dpOnDotnet.Projects;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Settings;

public sealed class SqliteSettingsStore(Database database, TimeProvider clock) : ISettingsStore
{
    private const int MaxHistory = 200;
    private const int MaxSummaryLength = 2000;
    private const string SelectSql = "SELECT version, settings_json, actor, created_at FROM settings_versions";

    public async Task<VersionedSettings> CurrentAsync(CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        return await LatestAsync(connection, ct) ?? throw new InvalidOperationException("No settings version exists.");
    }

    public async Task<IReadOnlyList<VersionedSettings>> HistoryAsync(int limit, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        await using var command = connection.Command($"{SelectSql} ORDER BY version DESC LIMIT @limit");
        command.Parameters.Bind("@limit", Math.Clamp(limit, 1, MaxHistory));
        return await ReadAllAsync(command, ct);
    }

    public async Task<VersionedSettings> SaveAsync(EncodingSettings settings, int expectedVersion, string actor, CancellationToken ct)
    {
        ThrowIfInvalid(settings);
        await using var connection = await database.OpenTunedAsync(ct);
        return await connection.WriteImmediateAsync(async () =>
        {
            var latest = await RequireLatestAsync(connection, ct);
            EnsureExpected(latest, expectedVersion);
            var now = clock.GetUtcNow();
            var version = latest.Version + 1;
            await InsertVersionAsync(connection, version, JsonColumns.Serialize(settings), actor, now, ct);
            var summary = ChangeSummary(latest.Settings, settings);
            await SqliteAuditLog.InsertAsync(connection, now, new AuditEvent(actor, "settings.save", Target(version), "ok", summary), ct);
            return new VersionedSettings(version, settings, actor, now);
        }, ct);
    }

    public async Task<VersionedSettings> RollbackAsync(int version, int expectedVersion, string actor, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        return await connection.WriteImmediateAsync(async () =>
        {
            var latest = await RequireLatestAsync(connection, ct);
            EnsureExpected(latest, expectedVersion);
            var source = await FindVersionAsync(connection, version, ct)
                ?? throw new KeyNotFoundException($"Settings version {version} was not found.");
            ThrowIfInvalid(source.Settings);
            var now = clock.GetUtcNow();
            var restored = latest.Version + 1;
            await InsertVersionAsync(connection, restored, JsonColumns.Serialize(source.Settings), actor, now, ct);
            await SqliteAuditLog.InsertAsync(connection, now, new AuditEvent(actor, "settings.rollback", Target(restored), "ok", $"Restored version {version}."), ct);
            return new VersionedSettings(restored, source.Settings, actor, now);
        }, ct);
    }

    private static string Target(int version) => $"settings:{version}";

    private static void ThrowIfInvalid(EncodingSettings settings)
    {
        var errors = SettingsValidator.Validate(settings);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(' ', errors));
        }
    }

    private static void EnsureExpected(VersionedSettings latest, int expectedVersion)
    {
        if (latest.Version != expectedVersion)
        {
            throw new ConflictException($"Settings are at version {latest.Version}. Reload and try again.");
        }
    }

    private static async Task<VersionedSettings> RequireLatestAsync(SqliteConnection connection, CancellationToken ct) =>
        await LatestAsync(connection, ct) ?? throw new InvalidOperationException("No settings version exists.");

    private static async Task<VersionedSettings?> LatestAsync(SqliteConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command($"{SelectSql} ORDER BY version DESC LIMIT 1");
        return (await ReadAllAsync(command, ct)).FirstOrDefault();
    }

    private static async Task<VersionedSettings?> FindVersionAsync(SqliteConnection connection, int version, CancellationToken ct)
    {
        await using var command = connection.Command($"{SelectSql} WHERE version = @version");
        command.Parameters.Bind("@version", version);
        return (await ReadAllAsync(command, ct)).FirstOrDefault();
    }

    private static async Task<IReadOnlyList<VersionedSettings>> ReadAllAsync(SqliteCommand command, CancellationToken ct)
    {
        var rows = new List<VersionedSettings>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            rows.Add(new VersionedSettings(
                reader.GetInt32(0),
                JsonColumns.Deserialize<EncodingSettings>(reader.GetString(1)),
                reader.GetString(2),
                SqliteTime.Parse(reader.GetString(3))));
        }

        return rows;
    }

    private static async Task InsertVersionAsync(SqliteConnection connection, int version, string json, string actor, DateTimeOffset at, CancellationToken ct)
    {
        await using var command = connection.Command(
            "INSERT INTO settings_versions (version, settings_json, actor, created_at) VALUES (@version, @json, @actor, @at)");
        command.Parameters.Bind("@version", version);
        command.Parameters.Bind("@json", json);
        command.Parameters.Bind("@actor", actor);
        command.Parameters.Bind("@at", SqliteTime.Format(at));
        await command.ExecuteNonQueryAsync(ct);
    }

    private static string Text(JsonNode? value) => value?.ToJsonString() ?? "none";

    private static string ChangeSummary(EncodingSettings before, EncodingSettings after)
    {
        var previous = JsonNode.Parse(JsonColumns.Serialize(before))!.AsObject();
        var next = JsonNode.Parse(JsonColumns.Serialize(after))!.AsObject();
        var changed = next
            .Where(field => !JsonNode.DeepEquals(previous[field.Key], field.Value))
            .Select(field => $"{field.Key}: {Text(previous[field.Key])} -> {Text(field.Value)}")
            .ToList();
        var summary = changed.Count == 0 ? "No fields changed." : $"Changed: {string.Join("; ", changed)}.";
        return summary.Length <= MaxSummaryLength ? summary : summary[..MaxSummaryLength];
    }
}
