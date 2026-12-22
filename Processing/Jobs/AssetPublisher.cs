using System.Text.Json;
using dpOnDotnet.Media;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Processing.Jobs;

public sealed record PublishedAsset(double DurationSeconds, int Width, int Height);

public sealed record PublishMarker(string JobId, double DurationSeconds, int Width, int Height);

public sealed record PublishedVersion(int Version, PublishMarker Marker);

public sealed class AssetPublisher(IMediaStorage storage, IProjectStore projects)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<int> PublishAsync(string projectId, string jobId, string stagingDirectory, PublishedAsset asset,
        CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var project = await FindProjectAsync(projectId, ct);
            var version = NextVersion(projectId, project.AssetVersion);
            var marker = new PublishMarker(jobId, asset.DurationSeconds, asset.Width, asset.Height);
            await File.WriteAllTextAsync(Path.Combine(stagingDirectory, JobLimits.PublishMarkerName),
                JsonSerializer.Serialize(marker), ct);
            await PlaceThumbnailAsync(projectId, stagingDirectory, ct);
            await storage.PublishAsync(stagingDirectory, projectId, version, ct);
            await projects.SetAssetAsync(projectId, version, asset.DurationSeconds, asset.Width, asset.Height, ct);
            return version;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task PlaceThumbnailAsync(string projectId, string stagingDirectory, CancellationToken ct)
    {
        var staged = Path.Combine(stagingDirectory, JobLimits.ThumbnailFileName);
        if (!File.Exists(staged))
        {
            return;
        }

        if (storage.ResolveThumbnail(projectId) is null)
        {
            await storage.SaveThumbnailAsync(staged, projectId, ct);
        }

        File.Delete(staged);
    }

    public async Task<PublishedVersion?> RecoverAsync(string projectId, string jobId, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var published = await FindPublishedAsync(projectId, jobId, ct);
            if (published is null)
            {
                return null;
            }

            var project = await FindProjectAsync(projectId, ct);
            if (project.AssetVersion is null || project.AssetVersion < published.Version)
            {
                var marker = published.Marker;
                await projects.SetAssetAsync(projectId, published.Version, marker.DurationSeconds, marker.Width, marker.Height, ct);
            }

            return published;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Project> FindProjectAsync(string projectId, CancellationToken ct) =>
        await projects.FindAsync(projectId, ct) ?? throw new KeyNotFoundException("The project was not found.");

    private int NextVersion(string projectId, int? currentVersion)
    {
        var highest = currentVersion ?? 0;
        foreach (var version in storage.PublishedVersions(projectId))
        {
            highest = Math.Max(highest, version);
        }

        return highest + 1;
    }

    private async Task<PublishedVersion?> FindPublishedAsync(string projectId, string jobId, CancellationToken ct)
    {
        foreach (var version in storage.PublishedVersions(projectId))
        {
            if (storage.ResolveAssetFile(projectId, version, JobLimits.PublishMarkerName) is not { } file)
            {
                continue;
            }

            await using var stream = storage.OpenRead(file);
            var marker = await JsonSerializer.DeserializeAsync<PublishMarker>(stream, cancellationToken: ct)
                ?? throw new InvalidOperationException("A publish marker is empty.");
            if (marker.JobId == jobId)
            {
                return new PublishedVersion(version, marker);
            }
        }

        return null;
    }
}
