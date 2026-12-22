using System.Globalization;

namespace dpOnDotnet.Processing.Packaging;

internal sealed record PlaylistSegment(string Uri, double Duration);

internal sealed record MediaPlaylist(IReadOnlyList<PlaylistSegment> Segments, bool EndList, bool Vod, string? InitUri)
{
    public static MediaPlaylist Parse(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        OutputCheck.That(lines.Length > 0 && lines[0] == "#EXTM3U", "A playlist header is missing.");
        var segments = new List<PlaylistSegment>();
        var endList = false;
        var vod = false;
        string? init = null;
        double? pending = null;
        foreach (var line in lines.Skip(1))
        {
            if (line.StartsWith("#EXTINF:", StringComparison.Ordinal))
            {
                pending = ParseDuration(line);
            }
            else if (line == "#EXT-X-ENDLIST")
            {
                endList = true;
            }
            else if (line == "#EXT-X-PLAYLIST-TYPE:VOD")
            {
                vod = true;
            }
            else if (line.StartsWith("#EXT-X-MAP:", StringComparison.Ordinal))
            {
                init = Quoted(line);
            }
            else if (!line.StartsWith('#') && pending is { } duration)
            {
                segments.Add(new PlaylistSegment(line, duration));
                pending = null;
            }
        }

        return new MediaPlaylist(segments, endList, vod, init);
    }

    private static double ParseDuration(string line)
    {
        var value = line["#EXTINF:".Length..].Split(',')[0];
        OutputCheck.That(double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var duration) && duration > 0,
            "A playlist duration is invalid.");
        return duration;
    }

    private static string Quoted(string line)
    {
        var start = line.IndexOf('"');
        var end = line.LastIndexOf('"');
        OutputCheck.That(start >= 0 && end > start, "A playlist map reference is invalid.");
        return line[(start + 1)..end];
    }
}
