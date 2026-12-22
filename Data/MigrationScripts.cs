using dpOnDotnet.Settings;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Data;

public static class MigrationScripts
{
    public static readonly IReadOnlyList<Migration> All =
    [
        new(1, CoreSchema),
        new(2, SettingsAndAuditSchema, SeedDefaultSettingsAsync),
        new(3, JobSchema),
        new(4, RecordDateIntoCreatedAt),
    ];

    private const string RecordDateIntoCreatedAt = """
        UPDATE projects
        SET created_at = substr(json_extract(extra_json, '$.recordedAt'), 1, 10) || 'T00:00:00.0000000Z',
            extra_json = json_remove(extra_json, '$.recordedAt')
        WHERE json_extract(extra_json, '$.recordedAt') GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]*';
        """;

    private const string CoreSchema = """
        CREATE TABLE projects (
            id TEXT PRIMARY KEY,
            title TEXT NOT NULL,
            description TEXT NOT NULL DEFAULT '',
            creator TEXT NOT NULL DEFAULT '',
            source TEXT NOT NULL CHECK (source IN ('youtube', 'selfhost')),
            youtube_id TEXT,
            youtube_json TEXT,
            is_hidden INTEGER NOT NULL DEFAULT 0 CHECK (is_hidden IN (0, 1)),
            total_views INTEGER NOT NULL DEFAULT 0,
            upload_status TEXT NOT NULL DEFAULT 'done',
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL,
            extra_json TEXT,
            version INTEGER NOT NULL DEFAULT 1,
            asset_version INTEGER,
            duration_seconds REAL,
            width INTEGER,
            height INTEGER,
            archived_at TEXT,
            origin TEXT NOT NULL DEFAULT 'native',
            search_text TEXT NOT NULL DEFAULT ''
        );
        CREATE INDEX idx_projects_listing ON projects (is_hidden, archived_at, created_at, id);
        CREATE INDEX idx_projects_youtube ON projects (youtube_id);
        CREATE TABLE categories (
            id TEXT PRIMARY KEY,
            title TEXT NOT NULL,
            description TEXT NOT NULL DEFAULT '',
            is_hidden INTEGER NOT NULL DEFAULT 0 CHECK (is_hidden IN (0, 1)),
            is_exclusive INTEGER NOT NULL DEFAULT 0 CHECK (is_exclusive IN (0, 1)),
            sort_order INTEGER NOT NULL DEFAULT 0,
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL,
            extra_json TEXT,
            version INTEGER NOT NULL DEFAULT 1,
            origin TEXT NOT NULL DEFAULT 'native'
        );
        CREATE INDEX idx_categories_order ON categories (is_hidden, sort_order, title);
        CREATE TABLE project_categories (
            project_id TEXT NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
            category_id TEXT NOT NULL REFERENCES categories (id) ON DELETE CASCADE,
            position INTEGER NOT NULL,
            PRIMARY KEY (project_id, category_id)
        ) WITHOUT ROWID;
        CREATE INDEX idx_project_categories_category ON project_categories (category_id, project_id);
        """;

    private const string SettingsAndAuditSchema = """
        CREATE TABLE settings_versions (
            version INTEGER PRIMARY KEY,
            settings_json TEXT NOT NULL,
            actor TEXT NOT NULL,
            created_at TEXT NOT NULL
        );
        CREATE TRIGGER settings_versions_no_update BEFORE UPDATE ON settings_versions
        BEGIN SELECT RAISE(ABORT, 'settings versions are append-only'); END;
        CREATE TRIGGER settings_versions_no_delete BEFORE DELETE ON settings_versions
        BEGIN SELECT RAISE(ABORT, 'settings versions are append-only'); END;
        CREATE TABLE audit_log (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            at TEXT NOT NULL,
            actor TEXT NOT NULL,
            action TEXT NOT NULL,
            target TEXT NOT NULL,
            outcome TEXT NOT NULL,
            detail TEXT,
            search_text TEXT NOT NULL DEFAULT ''
        );
        CREATE INDEX idx_audit_log_at ON audit_log (at);
        CREATE TRIGGER audit_log_no_update BEFORE UPDATE ON audit_log
        BEGIN SELECT RAISE(ABORT, 'audit entries are append-only'); END;
        CREATE TRIGGER audit_log_no_delete BEFORE DELETE ON audit_log
        BEGIN SELECT RAISE(ABORT, 'audit entries are append-only'); END;
        """;

    private const string JobSchema = """
        CREATE TABLE jobs (
            id TEXT PRIMARY KEY,
            project_id TEXT NOT NULL,
            owner TEXT NOT NULL,
            file_name TEXT NOT NULL,
            state TEXT NOT NULL,
            stage TEXT NOT NULL DEFAULT '',
            progress REAL,
            source_path TEXT,
            source_sha256 TEXT,
            source_bytes INTEGER NOT NULL DEFAULT 0,
            source_json TEXT,
            choices_json TEXT,
            settings_json TEXT,
            settings_version INTEGER,
            error TEXT,
            warnings_json TEXT NOT NULL DEFAULT '[]',
            attempts INTEGER NOT NULL DEFAULT 0,
            asset_version INTEGER,
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL
        );
        CREATE INDEX idx_jobs_state_created ON jobs (state, created_at, id);
        CREATE INDEX idx_jobs_project_created ON jobs (project_id, created_at);
        """;

    private static async Task SeedDefaultSettingsAsync(SqliteConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command(
            "INSERT INTO settings_versions (version, settings_json, actor, created_at) VALUES (1, @json, 'system', @at);");
        command.Parameters.Bind("@json", JsonColumns.Serialize(new EncodingSettings()));
        command.Parameters.Bind("@at", SqliteTime.Format(DateTimeOffset.UtcNow));
        await command.ExecuteNonQueryAsync(ct);
    }
}
