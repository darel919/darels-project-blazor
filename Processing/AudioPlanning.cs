using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing;

public sealed record AudioOptionSet(IReadOnlyList<AudioMode> Modes, IReadOnlyDictionary<AudioMode, string> Unavailable, bool IsSurround51);

public static class AudioPlanning
{
    private const int SurroundAacKbps = 384;
    private const int Ac3Kbps = 448;
    private const int CopiedSurroundEstimateKbps = 640;
    private const int MonoKbps = 64;
    private const int DefaultStereoKbps = 128;
    private const int SurroundChannels = 6;
    private static readonly HashSet<string> CopyableCodecs = ["aac", "ac3", "eac3"];

    public static AudioOptionSet Describe(SourceInfo source, EncodingSettings settings, FfmpegCapabilities capabilities)
    {
        var modes = new List<AudioMode>();
        var unavailable = new Dictionary<AudioMode, string>();
        if (source.Audio.Count == 0)
        {
            return new AudioOptionSet(modes, unavailable, false);
        }

        var surround = source.Audio.Where(IsSurround51).ToList();
        foreach (var mode in settings.AudioModes.Distinct())
        {
            var reason = UnavailableReason(mode, surround, capabilities);
            if (reason is null)
            {
                modes.Add(mode);
            }
            else
            {
                unavailable[mode] = reason;
            }
        }

        return new AudioOptionSet(modes, unavailable, surround.Count > 0);
    }

    public static void Validate(SourceInfo source, AudioMode mode, EncodingSettings settings, FfmpegCapabilities capabilities)
    {
        if (source.Audio.Count == 0)
        {
            return;
        }

        var options = Describe(source, settings, capabilities);
        if (options.Modes.Contains(mode))
        {
            return;
        }

        var reason = options.Unavailable.TryGetValue(mode, out var text) ? text : $"{mode} audio is not enabled.";
        throw new PlanException(reason);
    }

    public static IReadOnlyList<AudioRendition> Renditions(SourceInfo source, AudioMode mode, IReadOnlyList<int> requested, EncodingSettings settings)
    {
        if (source.Audio.Count == 0)
        {
            return [];
        }

        var stereoKbps = settings.Presets.Where(preset => preset.Enabled).Select(preset => preset.AudioBitrateKbps)
            .DefaultIfEmpty(DefaultStereoKbps).Max();
        var tracks = SelectTracks(source.Audio, requested);
        var renditions = new List<AudioRendition>();
        for (var position = 0; position < tracks.Count; position++)
        {
            var track = tracks[position];
            if (IsSurround51(track))
            {
                renditions.Add(Surround(track, mode));
            }

            renditions.Add(Stereo(track, stereoKbps, position == 0, settings.StereoDownmix));
        }

        return renditions;
    }

    public static bool IsSurround51(AudioStream track) => track.Channels == 6 && track.ChannelLayout is "5.1" or "5.1(side)";

    private static string? UnavailableReason(AudioMode mode, List<AudioStream> surround, FfmpegCapabilities capabilities)
    {
        if (mode == AudioMode.Aac)
        {
            return null;
        }

        if (surround.Count == 0)
        {
            return "Only 5.1 tracks offer this choice, and this source has none.";
        }

        return mode switch
        {
            AudioMode.Original => OriginalReason(surround),
            AudioMode.Ac3 when !capabilities.Encoders.Contains("ac3") => "This FFmpeg build has no AC-3 encoder.",
            _ => null,
        };
    }

    private static string? OriginalReason(List<AudioStream> surround) =>
        surround.FirstOrDefault(track => !CopyableCodecs.Contains(track.Codec)) is { } blocked
            ? $"The {blocked.Codec} 5.1 track cannot be copied into HLS; choose AAC or AC-3."
            : null;

    private static IReadOnlyList<AudioStream> SelectTracks(IReadOnlyList<AudioStream> audio, IReadOnlyList<int> requested)
    {
        if (requested.Count == 0)
        {
            return [audio.FirstOrDefault(track => track.IsDefault) ?? audio[0]];
        }

        return requested.Distinct()
            .Select(index => audio.FirstOrDefault(track => track.Index == index)
                ?? throw new PlanException($"Audio track {index} does not exist in the source."))
            .ToList();
    }

    private static AudioRendition Surround(AudioStream track, AudioMode mode)
    {
        var (codec, kbps) = mode switch
        {
            AudioMode.Ac3 => ("ac3", Ac3Kbps),
            AudioMode.Original => ("copy", CopiedSurroundEstimateKbps),
            _ => ("aac", SurroundAacKbps),
        };
        return new AudioRendition(RenditionName("surround", codec, track), track.Index, codec, SurroundChannels, kbps,
            LanguageOf(track), LabelOf(track, "5.1"), false, "surround", null);
    }

    private static AudioRendition Stereo(AudioStream track, int presetKbps, bool isDefault, StereoDownmix downmix)
    {
        var mono = track.Channels == 1;
        var layout = mono ? "Mono" : "Stereo";
        return new AudioRendition(RenditionName("stereo", "aac", track), track.Index, "aac", mono ? 1 : 2,
            mono ? MonoKbps : presetKbps, LanguageOf(track), LabelOf(track, layout), isDefault, "stereo", downmix);
    }

    private static string RenditionName(string group, string codec, AudioStream track) => $"{group}_{codec}_{track.Index}";

    private static string LanguageOf(AudioStream track) => track.Language ?? "und";

    private static string LabelOf(AudioStream track, string layout)
    {
        var name = track.Title ?? track.Language ?? $"Track {track.Index}";
        return $"{name} {layout}";
    }
}
