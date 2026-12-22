using dpOnDotnet.Data;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Processing;

public sealed class SqliteJobStore(Database database, TimeProvider clock) : IJobStore
{
    private const int MaxListLimit = 500;

    private static readonly string[] ColumnNames =
    [
        "id", "project_id", "owner", "file_name", "state", "stage", "progress", "source_path", "source_sha256",
        "source_bytes", "source_json", "choices_json", "settings_json", "settings_version", "error", "warnings_json",
        "attempts", "asset_version", "created_at", "updated_at",
    ];

    private static readonly string Columns = string.Join(", ", ColumnNames);

    private static readonly string InsertSql =
        $"INSERT INTO jobs ({Columns}) VALUES ({string.Join(", ", ColumnNames.Select(column => "@" + column))})";

    private static readonly string SaveSql =
        $"UPDATE jobs SET {string.Join(", ", ColumnNames.Where(column => column != "id").Select(column => $"{column} = @{column}"))} " +
        "WHERE id = @id AND state = @expectedState";

    private static readonly string ClaimSql = $"""
        UPDATE jobs SET state = @processing, attempts = attempts + 1, updated_at = @now
        WHERE id = (SELECT id FROM jobs WHERE state = @queued ORDER BY created_at, id LIMIT 1)
        RETURNING {Columns}
        """;

    private const string ProgressSql = """
        UPDATE jobs SET stage = @stage, progress = @progress, updated_at = @now
        WHERE id = @id AND state IN (@processing, @validating)
        """;

    public async Task<ProcessingJob> CreateAsync(ProcessingJob job, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        try
        {
            await ExecuteAsync(connection, InsertSql, Values(job), ct);
        }
        catch (SqliteException exception) when (SqliteErrors.IsUniqueViolation(exception))
        {
            throw new ConflictException($"Job {job.Id} already exists.");
        }

        return job;
    }

    public async Task<ProcessingJob?> FindAsync(string id, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        var jobs = await QueryAsync(connection, $"SELECT {Columns} FROM jobs WHERE id = @id", [("@id", id)], ct);
        return jobs.FirstOrDefault();
    }

    public async Task<IReadOnlyList<ProcessingJob>> ListAsync(int limit, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        return await QueryAsync(connection,
            $"SELECT {Columns} FROM jobs ORDER BY created_at DESC, id DESC LIMIT @limit",
            [("@limit", Math.Clamp(limit, 1, MaxListLimit))], ct);
    }

    public async Task<IReadOnlyList<ProcessingJob>> ListForProjectAsync(string projectId, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        return await QueryAsync(connection,
            $"SELECT {Columns} FROM jobs WHERE project_id = @projectId ORDER BY created_at DESC, id DESC",
            [("@projectId", projectId)], ct);
    }

    public async Task<ProcessingJob> SaveAsync(ProcessingJob job, JobState expectedState, CancellationToken ct)
    {
        if (job.State != expectedState && !JobTransitions.CanMove(expectedState, job.State))
        {
            throw new InvalidOperationException($"Job {job.Id} cannot move from {expectedState} to {job.State}.");
        }

        await using var connection = await database.OpenTunedAsync(ct);
        var parameters = Values(job).Append(("@expectedState", (object?)expectedState.ToString()));
        var rows = await ExecuteAsync(connection, SaveSql, parameters, ct);
        return rows == 1
            ? job
            : throw new ConflictException($"Job {job.Id} was changed by someone else. Reload and try again.");
    }

    public async Task<bool> ReportProgressAsync(string id, string stage, double? progress, CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        var rows = await ExecuteAsync(connection, ProgressSql,
        [
            ("@id", id),
            ("@stage", stage),
            ("@progress", progress),
            ("@now", Now()),
            ("@processing", nameof(JobState.Processing)),
            ("@validating", nameof(JobState.Validating)),
        ], ct);
        return rows > 0;
    }

    public async Task<ProcessingJob?> ClaimNextAsync(CancellationToken ct)
    {
        await using var connection = await database.OpenTunedAsync(ct);
        var claimed = await QueryAsync(connection, ClaimSql,
        [
            ("@processing", nameof(JobState.Processing)),
            ("@queued", nameof(JobState.Queued)),
            ("@now", Now()),
        ], ct);
        return claimed.FirstOrDefault();
    }

    public async Task<IReadOnlyList<ProcessingJob>> ListInterruptedAsync(CancellationToken ct)
    {
        var states = new[]
        {
            nameof(JobState.Uploading),
            nameof(JobState.Uploaded),
            nameof(JobState.Probing),
            nameof(JobState.Processing),
            nameof(JobState.Validating),
            nameof(JobState.CancelRequested),
        };
        await using var connection = await database.OpenTunedAsync(ct);
        return await QueryAsync(connection,
            $"SELECT {Columns} FROM jobs WHERE state IN (SELECT value FROM json_each(@states)) ORDER BY created_at, id",
            [("@states", JsonColumns.Serialize(states))], ct);
    }

    private string Now() => SqliteTime.Format(clock.GetUtcNow());

    private static IEnumerable<(string Name, object? Value)> Values(ProcessingJob job)
    {
        yield return ("@id", job.Id);
        yield return ("@project_id", job.ProjectId);
        yield return ("@owner", job.Owner);
        yield return ("@file_name", job.FileName);
        yield return ("@state", job.State.ToString());
        yield return ("@stage", job.Stage);
        yield return ("@progress", job.Progress);
        yield return ("@source_path", job.SourcePath);
        yield return ("@source_sha256", job.SourceSha256);
        yield return ("@source_bytes", job.SourceBytes);
        yield return ("@source_json", JsonColumns.SerializeNullable(job.Source));
        yield return ("@choices_json", JsonColumns.SerializeNullable(job.Choices));
        yield return ("@settings_json", JsonColumns.SerializeNullable(job.SettingsSnapshot));
        yield return ("@settings_version", job.SettingsVersion);
        yield return ("@error", job.Error);
        yield return ("@warnings_json", JsonColumns.Serialize(job.Warnings));
        yield return ("@attempts", job.Attempts);
        yield return ("@asset_version", job.AssetVersion);
        yield return ("@created_at", SqliteTime.Format(job.CreatedAt));
        yield return ("@updated_at", SqliteTime.Format(job.UpdatedAt));
    }

    private static async Task<int> ExecuteAsync(SqliteConnection connection, string sql, IEnumerable<(string Name, object? Value)> parameters, CancellationToken ct)
    {
        await using var command = connection.Command(sql);
        Bind(command, parameters);
        return await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<List<ProcessingJob>> QueryAsync(SqliteConnection connection, string sql, IEnumerable<(string Name, object? Value)> parameters, CancellationToken ct)
    {
        await using var command = connection.Command(sql);
        Bind(command, parameters);
        var jobs = new List<ProcessingJob>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            jobs.Add(Read(reader));
        }

        return jobs;
    }

    private static void Bind(SqliteCommand command, IEnumerable<(string Name, object? Value)> parameters)
    {
        foreach (var (name, value) in parameters)
        {
            command.Parameters.Bind(name, value);
        }
    }

    private static ProcessingJob Read(SqliteDataReader reader) => new()
    {
        Id = reader.GetString(0),
        ProjectId = reader.GetString(1),
        Owner = reader.GetString(2),
        FileName = reader.GetString(3),
        State = Enum.Parse<JobState>(reader.GetString(4)),
        Stage = reader.GetString(5),
        Progress = reader.IsDBNull(6) ? null : reader.GetDouble(6),
        SourcePath = NullableString(reader, 7),
        SourceSha256 = NullableString(reader, 8),
        SourceBytes = reader.GetInt64(9),
        Source = JsonColumns.DeserializeNullable<SourceInfo>(NullableString(reader, 10)),
        Choices = JsonColumns.DeserializeNullable<EncodeChoices>(NullableString(reader, 11)),
        SettingsSnapshot = JsonColumns.DeserializeNullable<EncodingSettings>(NullableString(reader, 12)),
        SettingsVersion = NullableInt(reader, 13),
        Error = NullableString(reader, 14),
        Warnings = JsonColumns.Deserialize<List<string>>(reader.GetString(15)),
        Attempts = reader.GetInt32(16),
        AssetVersion = NullableInt(reader, 17),
        CreatedAt = SqliteTime.Parse(reader.GetString(18)),
        UpdatedAt = SqliteTime.Parse(reader.GetString(19)),
    };

    private static string? NullableString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static int? NullableInt(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
}
