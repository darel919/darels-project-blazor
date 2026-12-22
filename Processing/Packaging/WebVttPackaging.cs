using System.Globalization;
using System.Text.RegularExpressions;

namespace dpOnDotnet.Processing.Packaging;

internal static partial class WebVttPackaging
{
    private const double MpegtsClockHz = 90000.0;

    public static string WithTimestampMap(string text, double startSeconds)
    {
        var newline = text.IndexOf('\n');
        var header = (newline < 0 ? text : text[..newline]).TrimEnd('\r');
        OutputCheck.That(header == "WEBVTT", "A subtitle file is not WebVTT.");
        var body = newline < 0 ? string.Empty : text[(newline + 1)..];
        CheckCues(body);
        var timestamp = (long)Math.Round(startSeconds * MpegtsClockHz, MidpointRounding.AwayFromZero);
        return $"WEBVTT\nX-TIMESTAMP-MAP=MPEGTS:{timestamp},LOCAL:00:00:00.000\n{body}";
    }

    private static void CheckCues(string body)
    {
        foreach (var line in body.Split('\n').Where(line => line.Contains("-->", StringComparison.Ordinal)))
        {
            var timing = TimingPattern().Match(line);
            OutputCheck.That(timing.Success && Seconds(timing.Groups["end"].Value) >= Seconds(timing.Groups["start"].Value),
                "A subtitle cue has invalid timing.");
        }
    }

    private static double Seconds(string timestamp) =>
        timestamp.Split(':').Aggregate(0.0, (total, part) => total * 60 + double.Parse(part, CultureInfo.InvariantCulture));

    [GeneratedRegex(@"^\s*(?<start>(\d+:)?[0-5]\d:[0-5]\d\.\d{3})\s+-->\s+(?<end>(\d+:)?[0-5]\d:[0-5]\d\.\d{3})(\s|$)")]
    private static partial Regex TimingPattern();

    public static string Playlist(string vttName, double durationSeconds)
    {
        var lines = new List<string>
        {
            "#EXTM3U",
            "#EXT-X-VERSION:3",
            $"#EXT-X-TARGETDURATION:{(int)Math.Ceiling(durationSeconds)}",
            "#EXT-X-MEDIA-SEQUENCE:0",
            "#EXT-X-PLAYLIST-TYPE:VOD",
            $"#EXTINF:{durationSeconds.ToString("0.000", CultureInfo.InvariantCulture)},",
            vttName,
            "#EXT-X-ENDLIST",
        };
        return string.Join('\n', lines) + "\n";
    }
}
