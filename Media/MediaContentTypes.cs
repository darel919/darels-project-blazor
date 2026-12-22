namespace dpOnDotnet.Media;

internal static class MediaContentTypes
{
    private static readonly IReadOnlyDictionary<string, string> ByExtension = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [".m3u8"] = "application/vnd.apple.mpegurl",
        [".ts"] = "video/mp2t",
        [".m4s"] = "video/iso.segment",
        [".mp4"] = "video/mp4",
        [".vtt"] = "text/vtt",
        [".jpg"] = "image/jpeg",
    };

    public static string? For(string name)
    {
        var dot = name.LastIndexOf('.');
        return dot < 0 ? null : ByExtension.GetValueOrDefault(name[dot..]);
    }

    public static bool IsPlaylist(string name) => name.EndsWith(".m3u8", StringComparison.Ordinal);
}
