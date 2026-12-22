using dpOnDotnet.Data;
using dpOnDotnet.Projects;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Tests;

internal static class SiteSeed
{
    public const string SentinelName = "dp-media-root";
    public const string CategoryId = "documentaries";
    public const string PublicId = "pub-1";
    public const string HiddenId = "hid-1";
    public const string PublicTitle = "Café \"Night\" 日本語 <b>bold</b> & more";
    public const string PublicDescription = "A plain summary of the public video.";
    public const string HiddenTitle = "Secret Hidden Title";
    public const string YouTubeId = "dQw4w9WgXcQ";
    public const int DurationSeconds = 42;

    private static readonly DateTimeOffset Created = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    public static async Task<string> CreateRootAsync(CancellationToken ct)
    {
        var root = Path.Combine(Path.GetTempPath(), "dp-site-" + Guid.NewGuid().ToString("N"));
        var media = Path.Combine(root, "media");
        Directory.CreateDirectory(Path.Combine(media, "dpThumbnails"));
        await File.WriteAllTextAsync(Path.Combine(media, SentinelName), "", ct);
        await File.WriteAllBytesAsync(Path.Combine(media, "dpThumbnails", PublicId + ".jpg"), [0xFF, 0xD8, 0xFF, 0xD9], ct);
        await SeedDatabaseAsync(Path.Combine(root, "dp.db"), ct);
        return root;
    }

    private static async Task SeedDatabaseAsync(string path, CancellationToken ct)
    {
        var database = new Database(path);
        await Migrations.ApplyAsync(database, ct);
        await new SqliteCategoryStore(database, TimeProvider.System).CreateAsync(new Category
        {
            Id = CategoryId,
            Title = "Documentaries",
            CreatedAt = Created,
            UpdatedAt = Created,
        }, ct);
        var projects = new SqliteProjectStore(database, TimeProvider.System);
        await projects.CreateAsync(new Project
        {
            Id = PublicId,
            Title = PublicTitle,
            Description = PublicDescription,
            Source = ProjectSources.YouTube,
            YouTubeId = YouTubeId,
            DurationSeconds = DurationSeconds,
            CategoryIds = [CategoryId],
            CreatedAt = Created,
            UpdatedAt = Created,
        }, ct);
        await projects.CreateAsync(new Project
        {
            Id = HiddenId,
            Title = HiddenTitle,
            Description = "Hidden description.",
            IsHidden = true,
            CategoryIds = [CategoryId],
            CreatedAt = Created,
            UpdatedAt = Created,
        }, ct);
        SqliteConnection.ClearAllPools();
    }
}
