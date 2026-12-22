using System.Text.RegularExpressions;

namespace dpOnDotnet.Processing.Packaging;

internal static class RenditionNames
{
    public const string Master = "master.m3u8";

    private static readonly Regex NamePattern = new(@"^[A-Za-z0-9][A-Za-z0-9_-]{0,47}\z", RegexOptions.CultureInvariant);

    public static string Validate(string name) =>
        NamePattern.IsMatch(name) ? name : throw new InvalidDataException("A rendition name is invalid.");

    public static string Playlist(string name) => $"{name}.m3u8";

    public static string Vtt(string name) => $"{name}.vtt";

    public static string Init(string name) => $"{name}_init.mp4";

    public static string SegmentPattern(string directory, string name, string extension) =>
        Path.Combine(directory, $"{name}_%05d.{extension}");

    public static bool IsBareFileName(string uri) =>
        uri.Length > 0 && uri == Path.GetFileName(uri) && uri != "." && uri != "..";
}
