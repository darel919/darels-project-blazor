using System.Globalization;

namespace dpOnDotnet.Processing.Packaging;

internal static class MasterPlaylist
{
    private const string SubtitleGroup = "subs";

    public static string Render(IReadOnlyList<VideoMeasure> videos, IReadOnlyList<AudioMeasure> audios,
        IReadOnlyList<SubtitleMeasure> subtitles)
    {
        var lines = new List<string> { "#EXTM3U", "#EXT-X-VERSION:7" };
        lines.AddRange(audios.Select(audio => AudioMedia(audio)));
        lines.AddRange(subtitles.Select(subtitle => SubtitleMedia(subtitle)));
        var ordered = videos
            .OrderBy(video => video.VideoRange != "SDR")
            .ThenBy(video => video.CodecString.StartsWith("hvc1", StringComparison.Ordinal))
            .ThenBy(video => video.Width * video.Height);
        foreach (var video in ordered)
        {
            lines.AddRange(Variants(video, audios, subtitles.Count > 0));
        }

        return string.Join('\n', lines) + "\n";
    }

    private static IEnumerable<string> Variants(VideoMeasure video, IReadOnlyList<AudioMeasure> audios, bool hasSubtitles)
    {
        if (audios.Count == 0)
        {
            yield return VariantLine(video, Bandwidth(video, null), null, hasSubtitles);
            yield break;
        }

        foreach (var group in audios.GroupBy(audio => audio.GroupId, StringComparer.Ordinal))
        {
            var representative = group.OrderBy(audio => audio.IsDefault ? 0 : 1).First();
            var bandwidth = group.Select(audio => Bandwidth(video, audio)).Aggregate(Larger);
            yield return VariantLine(video, bandwidth, representative, hasSubtitles);
        }
    }

    private static (long Peak, long Average) Bandwidth(VideoMeasure video, AudioMeasure? audio)
    {
        var stats = video.Stats;
        long peak = 0;
        for (var index = 0; index < stats.Bytes.Count; index++)
        {
            var bytes = stats.Bytes[index] + AudioBytes(audio, index);
            var duration = Math.Max(stats.Durations[index], 0.001);
            peak = Math.Max(peak, (long)Math.Ceiling(bytes * 8 / duration));
        }

        var totalBytes = stats.Bytes.Sum() + (audio?.Stats.Bytes.Sum() ?? 0);
        var totalSeconds = Math.Max(stats.Durations.Sum(), 0.001);
        return (peak, (long)Math.Ceiling(totalBytes * 8 / totalSeconds));
    }

    private static long AudioBytes(AudioMeasure? audio, int index) =>
        audio is not null && index < audio.Stats.Bytes.Count ? audio.Stats.Bytes[index] : 0;

    private static (long Peak, long Average) Larger((long Peak, long Average) left, (long Peak, long Average) right) =>
        (Math.Max(left.Peak, right.Peak), Math.Max(left.Average, right.Average));

    private static string VariantLine(VideoMeasure video, (long Peak, long Average) bandwidth, AudioMeasure? audio, bool hasSubtitles)
    {
        var codecs = audio is null ? video.CodecString : $"{video.CodecString},{audio.CodecString}";
        var attributes = new List<string>
        {
            $"BANDWIDTH={bandwidth.Peak}",
            $"AVERAGE-BANDWIDTH={bandwidth.Average}",
            $"RESOLUTION={video.Width}x{video.Height}",
            $"CODECS=\"{codecs}\"",
            $"FRAME-RATE={video.FrameRate.ToString("0.000", CultureInfo.InvariantCulture)}",
            $"VIDEO-RANGE={video.VideoRange}",
        };
        if (audio is not null)
        {
            attributes.Add($"AUDIO=\"{Attribute(audio.GroupId)}\"");
        }

        if (hasSubtitles)
        {
            attributes.Add($"SUBTITLES=\"{SubtitleGroup}\"");
        }

        return $"#EXT-X-STREAM-INF:{string.Join(',', attributes)}\n{video.Uri}";
    }

    private static string AudioMedia(AudioMeasure audio) =>
        $"#EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID=\"{Attribute(audio.GroupId)}\",NAME=\"{Attribute(audio.Label)}\"," +
        $"LANGUAGE=\"{Attribute(Language(audio.Language))}\",DEFAULT={Yes(audio.IsDefault)},AUTOSELECT=YES," +
        $"CHANNELS=\"{audio.Channels}\",URI=\"{audio.Uri}\"";

    private static string SubtitleMedia(SubtitleMeasure subtitle) =>
        $"#EXT-X-MEDIA:TYPE=SUBTITLES,GROUP-ID=\"{SubtitleGroup}\",NAME=\"{Attribute(subtitle.Label)}\"," +
        $"LANGUAGE=\"{Attribute(Language(subtitle.Language))}\",DEFAULT={Yes(subtitle.IsDefault)},AUTOSELECT=YES," +
        $"FORCED={Yes(subtitle.IsForced)},URI=\"{subtitle.Uri}\"";

    private static string Yes(bool value) => value ? "YES" : "NO";

    private static string Language(string language) => string.IsNullOrWhiteSpace(language) ? "und" : language;

    private static string Attribute(string value) =>
        value.Replace("\"", "'", StringComparison.Ordinal).Replace('\r', ' ').Replace('\n', ' ');
}
