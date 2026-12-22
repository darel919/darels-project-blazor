namespace dpOnDotnet.Processing;

public enum HdrKind { Sdr, Hdr10, Hlg, DolbyVision, Unknown }

public sealed record VideoStream(int Index, string Codec, int Width, int Height, int Rotation, int SarNum, int SarDen,
    int DisplayWidth, int DisplayHeight, int FrameRateNum, int FrameRateDen, bool IsVariableFrameRate, string PixelFormat,
    int BitDepth, string? ColorTransfer, string? ColorPrimaries, string? ColorSpace, string? ColorRange, bool IsInterlaced, HdrKind Hdr,
    HdrMetadata? Metadata = null, bool HasHdr10PlusMetadata = false)
{
    public bool HasHdrSignal => Hdr is HdrKind.Hdr10 or HdrKind.Hlg
        || (Hdr == HdrKind.DolbyVision && ColorTransfer is "smpte2084" or "arib-std-b67");

    public string? TimeBase { get; init; }

    public string? DisplayAspectRatio { get; init; }
}

public sealed record AudioStream(int Index, string Codec, int Channels, string? ChannelLayout, string? Language, string? Title, bool IsDefault);

public sealed record SubtitleStream(int Index, string Codec, string? Language, string? Title, bool IsForced, bool IsDefault, bool IsText);

public sealed record SourceInfo(string Container, double DurationSeconds, long SizeBytes, VideoStream Video,
    IReadOnlyList<AudioStream> Audio, IReadOnlyList<SubtitleStream> Subtitles)
{
    public bool IsPortrait => Video.DisplayHeight > Video.DisplayWidth;
}

public sealed class UnsupportedMediaException(string message) : Exception(message);

public sealed class UnsupportedOrientationException(string message) : Exception(message);

public interface IMediaProbe
{
    Task<SourceInfo> ProbeAsync(string path, CancellationToken ct);
}

public sealed record FfmpegCapabilities(string FfmpegVersion, string FfprobeVersion, IReadOnlySet<string> Encoders, IReadOnlySet<string> Filters)
{
    public bool CanToneMap => Filters.Contains("zscale") && Filters.Contains("tonemap");
    public bool CanEncodeHdr => Encoders.Contains("libx265");
}

public interface ICapabilityDetector
{
    Task<FfmpegCapabilities> GetAsync(CancellationToken ct);
}
