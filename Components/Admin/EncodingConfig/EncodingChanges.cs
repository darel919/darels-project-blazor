using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using dpOnDotnet.Components.Admin.Shared;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Components.Admin.EncodingConfig;

public sealed record SettingValue(string Field, string Value);

public sealed record SettingChange(string Field, string Before, string After);

public static class EncodingChanges
{
    public static IReadOnlyList<SettingChange> Between(EncodingSettings before, EncodingSettings after)
    {
        var previous = Rows(before);
        var next = Rows(after);
        var changes = new List<SettingChange>();
        for (var index = 0; index < previous.Count && index < next.Count; index++)
        {
            if (previous[index].Value != next[index].Value)
            {
                changes.Add(new SettingChange(previous[index].Field, previous[index].Value, next[index].Value));
            }
        }

        return changes;
    }

    public static string Digest(EncodingSettings settings)
    {
        var canonical = string.Join('\n', Rows(settings).Select(row => $"{row.Field}={row.Value}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    public static IReadOnlyList<SettingValue> Rows(EncodingSettings settings)
    {
        var rows = new List<SettingValue>();
        foreach (var preset in settings.Presets)
        {
            rows.AddRange(PresetRows(preset));
        }

        rows.AddRange(PolicyRows(settings));
        rows.AddRange(LimitRows(settings));
        return rows;
    }

    private static IEnumerable<SettingValue> PresetRows(QualityPreset preset)
    {
        yield return new SettingValue($"{preset.Name}: enabled", Flag(preset.Enabled));
        yield return new SettingValue($"{preset.Name}: short edge (px)", Number(preset.ShortEdge));
        yield return new SettingValue($"{preset.Name}: video bitrate (kbps)", Number(preset.VideoBitrateKbps));
        yield return new SettingValue($"{preset.Name}: maxrate (kbps)", Number(preset.MaxRateKbps));
        yield return new SettingValue($"{preset.Name}: buffer (kbps)", Number(preset.BufSizeKbps));
        yield return new SettingValue($"{preset.Name}: audio bitrate (kbps)", Number(preset.AudioBitrateKbps));
    }

    private static IEnumerable<SettingValue> PolicyRows(EncodingSettings settings)
    {
        yield return new SettingValue("Default maximum short edge (px)", Number(settings.DefaultMaxShortEdge));
        yield return new SettingValue("HEVC outputs", Flag(settings.EnableHevc));
        yield return new SettingValue("AV1 outputs", Flag(settings.EnableAv1));
        yield return new SettingValue("HDR outputs", Flag(settings.EnableHdr));
        yield return new SettingValue("HDR checked by default", Flag(settings.HdrCheckedByDefault));
        yield return new SettingValue("Encoder fallback", settings.EncoderFallback.ToString());
        yield return new SettingValue("Audio modes", string.Join(", ", settings.AudioModes));
        yield return new SettingValue("Default audio mode", settings.DefaultAudioMode.ToString());
        yield return new SettingValue("Stereo fallback downmix", settings.StereoDownmix.ToString());
        yield return new SettingValue("Loudness normalization", Flag(settings.LoudnessNormalization));
        yield return new SettingValue("Loudness target (LUFS)", settings.LoudnessTargetLufs.ToString("0.0", CultureInfo.InvariantCulture));
        yield return new SettingValue("Outro by default", Flag(settings.IncludeOutroByDefault));
    }

    private static IEnumerable<SettingValue> LimitRows(EncodingSettings settings)
    {
        yield return new SettingValue("Segment length (s)", Number(settings.SegmentSeconds));
        yield return new SettingValue("Maximum upload", AdminFormat.Bytes(settings.MaxUploadBytes));
        yield return new SettingValue("Concurrent jobs", Number(settings.ConcurrentJobs));
        yield return new SettingValue("FFmpeg threads (0 = automatic)", Number(settings.FfmpegThreads));
        yield return new SettingValue("Job timeout (min)", Number(settings.JobTimeoutMinutes));
        yield return new SettingValue("Staging retention (h)", Number(settings.StagingRetentionHours));
    }

    private static string Flag(bool value) => value ? "on" : "off";

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
