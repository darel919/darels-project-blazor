using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml;
using dpOnDotnet.Components.Formatting;
using dpOnDotnet.Components.Watch;
using dpOnDotnet.Media;
using dpOnDotnet.Projects;
using dpOnDotnet.Seo;

namespace dpOnDotnet.Components.Seo;

public static class VideoJsonLd
{
    private const string YouTubeEmbedBase = "https://www.youtube-nocookie.com/embed/";

    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.Default,
    };

    public static string? Build(Project project, PublicOrigin origin, PlaybackSource playback)
    {
        if (string.IsNullOrWhiteSpace(project.Description))
        {
            return null;
        }

        var node = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "VideoObject",
            ["name"] = project.Title,
            ["description"] = DescriptionText.Plain(project.Description),
            ["thumbnailUrl"] = new[] { origin.Absolute(MediaUrls.Thumbnail(project.Id)).ToString() },
            ["uploadDate"] = project.CreatedAt.ToString("O", CultureInfo.InvariantCulture),
            ["url"] = origin.Absolute($"/watch?v={Uri.EscapeDataString(project.Id)}").ToString(),
        };

        if (project.DurationSeconds is { } seconds and > 0)
        {
            node["duration"] = XmlConvert.ToString(TimeSpan.FromSeconds(seconds));
        }

        AddPlaybackUrls(node, origin, playback);
        return JsonSerializer.Serialize(node, Options);
    }

    private static void AddPlaybackUrls(Dictionary<string, object?> node, PublicOrigin origin, PlaybackSource playback)
    {
        switch (playback.Kind)
        {
            case PlaybackKind.SelfHosted when playback.MasterUrl is not null:
                node["contentUrl"] = origin.Absolute(playback.MasterUrl).ToString();
                break;
            case PlaybackKind.YouTube when playback.YouTubeId is not null:
                node["embedUrl"] = YouTubeEmbedBase + Uri.EscapeDataString(playback.YouTubeId);
                break;
        }
    }
}
