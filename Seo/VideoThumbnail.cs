using dpOnDotnet.Components.Formatting;
using dpOnDotnet.Media;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Seo;

internal static class VideoThumbnail
{
    public static string? UrlFor(Project project, IMediaStorage storage, PublicOrigin origin)
    {
        if (storage.ResolveThumbnail(project.Id) is not null)
        {
            return origin.Absolute(MediaUrls.Thumbnail(project.Id));
        }

        return project.Source == ProjectSources.YouTube && !string.IsNullOrWhiteSpace(project.YouTubeId)
            ? $"https://i.ytimg.com/vi/{Uri.EscapeDataString(project.YouTubeId)}/hqdefault.jpg"
            : null;
    }
}
