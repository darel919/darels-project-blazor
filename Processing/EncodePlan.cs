using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing;

public sealed record EncodeChoices
{
    public IReadOnlyList<string> PresetNames { get; init; } = [];
    public VideoCodecChoice VideoCodec { get; init; } = VideoCodecChoice.Compatible;
    public bool Hdr { get; init; }
    public AudioMode AudioMode { get; init; } = AudioMode.Aac;
    public IReadOnlyList<int> AudioStreamIndexes { get; init; } = [];
    public IReadOnlyList<int> SubtitleStreamIndexes { get; init; } = [];
    public bool IncludeOutro { get; init; } = true;
}

public sealed record OutputSize(string PresetName, int Width, int Height, QualityPreset Preset, bool Selected, bool Default);

public sealed record AvailableOptions(IReadOnlyList<OutputSize> Sizes, bool HdrAvailable, string? HdrUnavailableReason,
    IReadOnlyList<AudioMode> AudioModes, IReadOnlyDictionary<AudioMode, string> UnavailableAudioModes, bool IsSurround51,
    IReadOnlyList<string> Warnings, long EstimatedOutputBytes, IReadOnlyList<VideoCodecChoice> VideoCodecs,
    IReadOnlyDictionary<VideoCodecChoice, string> UnavailableVideoCodecs);

public sealed record VideoRendition(string Name, int Width, int Height, QualityPreset Preset, bool Hdr, string Codec, string Encoder);

public sealed record AudioRendition(string Name, int SourceIndex, string Codec, int Channels, int BitrateKbps, string Language,
    string Label, bool IsDefault, string GroupId, StereoDownmix? Downmix);

public sealed record SubtitleRendition(string Name, int SourceIndex, string Language, string Label, bool IsForced, bool IsDefault);

public sealed record EncodePlan(IReadOnlyList<VideoRendition> Videos, IReadOnlyList<AudioRendition> Audios,
    IReadOnlyList<SubtitleRendition> Subtitles, bool ToneMap, bool Deinterlace, int Rotation, int FrameRateNum, int FrameRateDen,
    int SegmentSeconds, bool IncludeOutro, bool LoudnessNormalization, double LoudnessTargetLufs, IReadOnlyList<string> Warnings);

public sealed class PlanException(string message) : Exception(message);

public interface IEncodePlanner
{
    AvailableOptions Describe(SourceInfo source, EncodingSettings settings, FfmpegCapabilities capabilities);
    EncodePlan Plan(SourceInfo source, EncodeChoices choices, EncodingSettings settings, FfmpegCapabilities capabilities);
}
