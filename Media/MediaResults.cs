using Microsoft.Net.Http.Headers;

namespace dpOnDotnet.Media;

internal static class MediaResults
{
    private const string PublicSegmentCache = "public, max-age=86400";
    private const string PublicPlaylistCache = "public, max-age=60";
    private const string PublicThumbnailCache = "public, no-cache";
    private const string PrivateCache = "private, no-store";
    private const string PlaceholderCache = "public, max-age=60";
    private const string PlaceholderPath = "/placeholder.svg";

    public static IResult File(HttpContext http, string path, string contentType, MediaAccess access, bool playlist) =>
        Send(http, path, contentType, CacheControl(access, playlist));

    public static IResult Thumbnail(HttpContext http, string path, string contentType, MediaAccess access) =>
        Send(http, path, contentType, access == MediaAccess.AuthorOnly ? PrivateCache : PublicThumbnailCache);

    private static IResult Send(HttpContext http, string path, string contentType, string cacheControl)
    {
        var info = new FileInfo(path);
        http.Response.Headers[HeaderNames.CacheControl] = cacheControl;
        var entityTag = new EntityTagHeaderValue($"\"{info.Length:x}-{info.LastWriteTimeUtc.Ticks:x}\"");
        return Results.File(
            path,
            contentType,
            lastModified: new DateTimeOffset(info.LastWriteTimeUtc),
            entityTag: entityTag,
            enableRangeProcessing: true);
    }

    public static IResult Placeholder(HttpContext http)
    {
        http.Response.Headers[HeaderNames.CacheControl] = PlaceholderCache;
        return Results.Redirect(PlaceholderPath);
    }

    private static string CacheControl(MediaAccess access, bool playlist) => access switch
    {
        MediaAccess.AuthorOnly => PrivateCache,
        _ when playlist => PublicPlaylistCache,
        _ => PublicSegmentCache,
    };
}
