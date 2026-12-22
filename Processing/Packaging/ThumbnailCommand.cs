using System.Globalization;

namespace dpOnDotnet.Processing.Packaging;

internal static class ThumbnailCommand
{
    public const int MaxLongEdge = 1280;

    public static double TimestampSeconds(double durationSeconds)
    {
        var target = Math.Max(1.0, 0.25 * durationSeconds);
        return target < durationSeconds ? target : durationSeconds / 2;
    }

    public static string[] Build(string sourcePath, SourceInfo source, double seconds, string outputPath)
    {
        var isHdr = source.Video.HasHdrSignal;
        var filters = isHdr ? $"{VideoFilters.ToneMapChain},{Scale()}" : $"{Scale()},format=yuv420p";
        return
        [
            "-hide_banner", "-nostdin", "-y", "-loglevel", "error", "-protocol_whitelist", "file",
            "-ss", seconds.ToString("0.000", CultureInfo.InvariantCulture),
            "-i", sourcePath,
            "-frames:v", "1", "-vf", filters, "-c:v", "mjpeg", "-q:v", "3", "-f", "image2", outputPath,
        ];
    }

    public static string Scale() =>
        $"scale='min({MaxLongEdge},iw)':'min({MaxLongEdge},ih)':force_original_aspect_ratio=decrease";
}
