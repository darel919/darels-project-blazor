using System.Globalization;

namespace dpOnDotnet.Processing.Packaging;

internal static class FfmpegArgs
{
    public static List<string> Base(string logLevel) =>
        ["-hide_banner", "-nostdin", "-y", "-nostats", "-loglevel", logLevel, "-protocol_whitelist", "file,pipe", "-progress", "pipe:1"];

    public static void AddInput(List<string> args, string path) => args.AddRange(["-i", path]);

    public static string[] Threads(int threads) =>
        threads > 0 ? new[] { "-threads", threads.ToString(CultureInfo.InvariantCulture) } : Array.Empty<string>();

    public static List<string> HlsVideo(string name, string directory, int seconds, bool fragmented)
    {
        var args = Hls(seconds, "independent_segments");
        if (fragmented)
        {
            args.AddRange(["-hls_segment_type", "fmp4", "-hls_fmp4_init_filename", RenditionNames.Init(name),
                "-hls_segment_filename", RenditionNames.SegmentPattern(directory, name, "m4s")]);
        }
        else
        {
            args.AddRange(["-hls_segment_filename", RenditionNames.SegmentPattern(directory, name, "ts"), "-muxdelay", "0",
                "-muxpreload", "0"]);
        }

        args.Add(Path.Combine(directory, RenditionNames.Playlist(name)));
        return args;
    }

    public static List<string> HlsAudio(string name, string directory, int seconds)
    {
        var args = Hls(seconds, "split_by_time");
        args.AddRange(["-hls_segment_filename", RenditionNames.SegmentPattern(directory, name, "ts"), "-muxdelay", "0",
            "-muxpreload", "0"]);
        args.Add(Path.Combine(directory, RenditionNames.Playlist(name)));
        return args;
    }

    private static List<string> Hls(int seconds, string flags) =>
        ["-f", "hls", "-hls_time", seconds.ToString(CultureInfo.InvariantCulture), "-hls_playlist_type", "vod",
            "-hls_list_size", "0", "-hls_flags", flags];
}
