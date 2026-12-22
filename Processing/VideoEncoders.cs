namespace dpOnDotnet.Processing;

public static class VideoEncoders
{
    public const string H264 = "libx264";
    public const string Hevc = "libx265";
    public const string SvtAv1 = "libsvtav1";
    public static readonly IReadOnlyList<string> Av1Candidates = [SvtAv1, "libaom-av1", "librav1e"];

    public static string? Av1(FfmpegCapabilities capabilities) =>
        Av1Candidates.FirstOrDefault(name => capabilities.Encoders.Contains(name));
}
