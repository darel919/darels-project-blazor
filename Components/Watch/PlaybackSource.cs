using dpOnDotnet.Media;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Components.Watch;

public enum PlaybackKind
{
    SelfHosted,
    YouTube,
    Unavailable,
}

public sealed record PlaybackSource(PlaybackKind Kind, string? MasterUrl, string? YouTubeId)
{
    public static PlaybackSource Resolve(Project project, bool hasLegacyMaster)
    {
        if (project.Source == ProjectSources.SelfHosted && (project.AssetVersion is not null || hasLegacyMaster))
        {
            return new PlaybackSource(PlaybackKind.SelfHosted, MasterUrlFor(project), null);
        }

        if (!string.IsNullOrWhiteSpace(project.YouTubeId))
        {
            return new PlaybackSource(PlaybackKind.YouTube, null, project.YouTubeId);
        }

        return new PlaybackSource(PlaybackKind.Unavailable, null, null);
    }

    private static string MasterUrlFor(Project project) =>
        project.AssetVersion is { } version
            ? MediaUrls.AssetMaster(project.Id, version)
            : MediaUrls.LegacyMaster(project.Id);
}
