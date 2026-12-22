namespace dpOnDotnet.Processing.Packaging;

internal static class CodecStrings
{
    public static string Video(ProbedStream stream) => stream.CodecName switch
    {
        "h264" => $"avc1.{H264Profile(stream.Profile)}{stream.Level:x2}",
        "hevc" => $"hvc1.{HevcProfile(stream.Profile)}.L{stream.Level}.B0",
        "av1" => $"av01.0.{stream.Level:00}M.{BitDepth(stream.PixelFormat):00}",
        _ => throw new UnsupportedMediaException("The encoded video codec is not supported for HLS."),
    };

    public static string Audio(string codecName) => codecName switch
    {
        "aac" => "mp4a.40.2",
        "ac3" => "ac-3",
        "eac3" => "ec-3",
        _ => throw new UnsupportedMediaException("The encoded audio codec is not supported for HLS."),
    };

    public static string Range(string colorTransfer) => colorTransfer switch
    {
        "smpte2084" => "PQ",
        "arib-std-b67" => "HLG",
        _ => "SDR",
    };

    private static int BitDepth(string pixelFormat) => pixelFormat.Contains("12", StringComparison.Ordinal) ? 12
        : pixelFormat.Contains("10", StringComparison.Ordinal) ? 10
        : 8;

    private static string H264Profile(string profile) => profile switch
    {
        "Constrained Baseline" => "42e0",
        "Baseline" => "4200",
        "Main" => "4d00",
        "High" => "6400",
        "High 10" => "6e00",
        _ => throw new UnsupportedMediaException("The H.264 profile is not supported for HLS."),
    };

    private static string HevcProfile(string profile) => profile switch
    {
        "Main" => "1.6",
        "Main 10" => "2.4",
        _ => throw new UnsupportedMediaException("The HEVC profile is not supported for HLS."),
    };
}
