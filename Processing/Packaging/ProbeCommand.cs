namespace dpOnDotnet.Processing.Packaging;

internal static class ProbeCommand
{
    public static string[] Describe(string path) =>
        ["-v", "error", "-protocol_whitelist", "file", "-print_format", "json", "-show_format", "-show_streams", path];

    public static string[] Playlist(string path) =>
        ["-v", "error", "-allowed_extensions", "ALL", "-protocol_whitelist", "file", "-print_format", "json",
            "-show_format", "-show_streams", path];

    public static string[] Keyframes(string playlist) =>
        ["-v", "error", "-allowed_extensions", "ALL", "-protocol_whitelist", "file", "-select_streams", "v:0",
            "-show_entries", "packet=pts_time,flags", "-of", "csv=p=0", playlist];
}
