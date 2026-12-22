using System.Text.RegularExpressions;

namespace dpOnDotnet.Processing.Jobs;

public sealed record HlsVariant(string Uri, int Width, int Height);

public static partial class HlsPlaylist
{
    private const string StreamInfoTag = "#EXT-X-STREAM-INF:";
    private const string EndListTag = "#EXT-X-ENDLIST";

    public static IReadOnlyList<HlsVariant> ReadVariants(string masterText)
    {
        var lines = Lines(masterText);
        var variants = new List<HlsVariant>();
        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].StartsWith(StreamInfoTag, StringComparison.Ordinal))
            {
                continue;
            }

            var resolution = ResolutionPattern().Match(lines[index]);
            var uri = NextUri(lines, index) ?? throw new JobFailure("The packaged master playlist is incomplete.");
            if (!resolution.Success)
            {
                throw new JobFailure("The packaged master playlist is missing a resolution.");
            }

            variants.Add(new HlsVariant(uri, int.Parse(resolution.Groups[1].Value), int.Parse(resolution.Groups[2].Value)));
        }

        return variants;
    }

    public static IReadOnlyList<string> ReadMediaUris(string masterText) =>
        MediaUriPattern().Matches(masterText).Select(match => match.Groups[1].Value).ToList();

    public static IReadOnlyList<string> ReadSegmentUris(string playlistText) =>
        Lines(playlistText).Where(line => !line.StartsWith('#')).ToList();

    public static bool IsVod(string playlistText) => Lines(playlistText).Contains(EndListTag);

    public static string ResolveInside(string directory, string uri)
    {
        if (Path.IsPathRooted(uri) || uri.Contains("..", StringComparison.Ordinal) || uri.Contains('\\')
            || uri.Contains(':'))
        {
            throw new JobFailure("The packaged playlist references an invalid file.");
        }

        var root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, uri));
        return full.StartsWith(root, StringComparison.Ordinal)
            ? full
            : throw new JobFailure("The packaged playlist references an invalid file.");
    }

    private static string[] Lines(string text) =>
        text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static string? NextUri(string[] lines, int index) =>
        lines.Skip(index + 1).FirstOrDefault(line => !line.StartsWith('#'));

    [GeneratedRegex(@"RESOLUTION=(\d+)x(\d+)")]
    private static partial Regex ResolutionPattern();

    [GeneratedRegex("URI=\"([^\"]+)\"")]
    private static partial Regex MediaUriPattern();
}
