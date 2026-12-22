using Microsoft.Net.Http.Headers;

namespace dpOnDotnet.Media;

internal static class MediaResults
{
    private const string PublicSegmentCache = "public, max-age=86400";
    private const string PublicUnversionedSegmentCache = "public, no-cache";
    private const string PublicPlaylistCache = "public, max-age=60";
    private const string PublicThumbnailCache = "public, no-cache";
    private const string PrivateCache = "private, no-store";
    private const string PlaceholderCache = "public, max-age=60";
    private const string PlaceholderPath = "/placeholder.svg";

    public static IResult File(HttpContext http, IMediaStorage storage, MediaFile file, string contentType, MediaAccess access,
        bool playlist, bool versioned) =>
        Send(http, storage, file, contentType, CacheControl(access, playlist, versioned));

    public static IResult Thumbnail(HttpContext http, IMediaStorage storage, MediaFile file, string contentType, MediaAccess access) =>
        Send(http, storage, file, contentType, access == MediaAccess.AuthorOnly ? PrivateCache : PublicThumbnailCache);

    private static IResult Send(HttpContext http, IMediaStorage storage, MediaFile file, string contentType, string cacheControl)
    {
        http.Response.Headers[HeaderNames.CacheControl] = cacheControl;
        var modified = new DateTimeOffset(file.LastWriteUtc);
        var entityTag = new EntityTagHeaderValue($"\"{file.Length:x}-{file.LastWriteUtc.Ticks:x}\"");
        return file.LocalPath is { } path
            ? Results.File(path, contentType, lastModified: modified, entityTag: entityTag, enableRangeProcessing: true)
            : Results.Stream(storage.OpenRead(file), contentType, lastModified: modified, entityTag: entityTag,
                enableRangeProcessing: true);
    }

    public static IResult Placeholder(HttpContext http)
    {
        http.Response.Headers[HeaderNames.CacheControl] = PlaceholderCache;
        return Results.Redirect(PlaceholderPath);
    }

    private static string CacheControl(MediaAccess access, bool playlist, bool versioned) => access switch
    {
        MediaAccess.AuthorOnly => PrivateCache,
        _ when playlist => PublicPlaylistCache,
        _ when versioned => PublicSegmentCache,
        _ => PublicUnversionedSegmentCache,
    };
}
