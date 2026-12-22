using dpOnDotnet.Data;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;
using Microsoft.Data.Sqlite;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "dp-settings-" + Guid.NewGuid().ToString("N"));
    private readonly string databasePath;

    public SettingsStoreTests()
    {
        Directory.CreateDirectory(root);
        databasePath = Path.Combine(root, "settings.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Save_creates_the_next_version_snapshot()
    {
        var store = await OpenStoreAsync();
        var changed = new EncodingSettings { EnableHevc = true, SegmentSeconds = 4 };

        var saved = await store.SaveAsync(changed, 1, "admin", CancellationToken.None);

        Assert.Equal(2, saved.Version);
        Assert.Equal("admin", saved.Actor);
        Assert.True(saved.Settings.EnableHevc);
        Assert.Equal(4, saved.Settings.SegmentSeconds);
        var current = await store.CurrentAsync(CancellationToken.None);
        Assert.Equal(2, current.Version);
        Assert.Equal(JsonColumns.Serialize(changed), JsonColumns.Serialize(current.Settings));
    }

    [Fact]
    public async Task Stale_expected_version_is_rejected_without_writing()
    {
        var store = await OpenStoreAsync();
        await store.SaveAsync(new EncodingSettings { EnableHevc = true }, 1, "first", CancellationToken.None);

        await Assert.ThrowsAsync<ConflictException>(
            () => store.SaveAsync(new EncodingSettings { EnableAv1 = true }, 1, "stale", CancellationToken.None));

        var current = await store.CurrentAsync(CancellationToken.None);
        Assert.Equal(2, current.Version);
        Assert.True(current.Settings.EnableHevc);
        Assert.False(current.Settings.EnableAv1);
        Assert.Equal(2, (await store.HistoryAsync(10, CancellationToken.None)).Count);
    }

    [Fact]
    public async Task Rollback_restores_an_earlier_configuration_as_a_new_version()
    {
        var store = await OpenStoreAsync();
        var first = await store.CurrentAsync(CancellationToken.None);
        await store.SaveAsync(new EncodingSettings { EnableHevc = true, SegmentSeconds = 4 }, 1, "admin", CancellationToken.None);

        var rolledBack = await store.RollbackAsync(1, 2, "admin", CancellationToken.None);

        Assert.Equal(3, rolledBack.Version);
        Assert.Equal(JsonColumns.Serialize(first.Settings), JsonColumns.Serialize(rolledBack.Settings));
        var current = await store.CurrentAsync(CancellationToken.None);
        Assert.Equal(3, current.Version);
        Assert.False(current.Settings.EnableHevc);
        Assert.Equal(6, current.Settings.SegmentSeconds);
    }

    [Fact]
    public async Task Values_and_history_survive_reopening()
    {
        var store = await OpenStoreAsync();
        await store.SaveAsync(new EncodingSettings { EnableAv1 = true }, 1, "admin", CancellationToken.None);
        await store.SaveAsync(new EncodingSettings { EnableAv1 = true, EnableHdr = false }, 2, "admin", CancellationToken.None);
        SqliteConnection.ClearAllPools();

        var reopened = await OpenStoreAsync();
        var current = await reopened.CurrentAsync(CancellationToken.None);
        var history = await reopened.HistoryAsync(10, CancellationToken.None);

        Assert.Equal(3, current.Version);
        Assert.True(current.Settings.EnableAv1);
        Assert.False(current.Settings.EnableHdr);
        Assert.Equal(new[] { 3, 2, 1 }, history.Select(entry => entry.Version));
        Assert.Equal(new[] { "admin", "admin", "system" }, history.Select(entry => entry.Actor));
    }

    private async Task<SqliteSettingsStore> OpenStoreAsync()
    {
        var database = new Database(databasePath);
        await Migrations.ApplyAsync(database, CancellationToken.None);
        return new SqliteSettingsStore(database, TimeProvider.System);
    }
}
