namespace dpOnDotnet.Media;

public static class MediaEndpoints
{
    private static readonly string[] ReadMethods = [HttpMethods.Get, HttpMethods.Head];

    public static IEndpointRouteBuilder MapDarelMedia(this IEndpointRouteBuilder endpoints)
    {
        MapSegment(endpoints, "/watch/segment/{requested}");
        MapSegment(endpoints, "/dp/watch/segment/{requested}");
        MapThumbnail(endpoints, "/thumb");
        MapThumbnail(endpoints, "/dp/thumb");
        endpoints.MapMethods(
                "/media/{projectId}/{version:int}/{**path}",
                ReadMethods,
                (HttpContext http, string projectId, int version, string path, MediaDelivery delivery, CancellationToken ct) =>
                    delivery.AssetAsync(http, projectId, version, path, ct))
            .AllowAnonymous();
        return endpoints;
    }

    private static void MapSegment(IEndpointRouteBuilder endpoints, string pattern)
    {
        endpoints.MapMethods(
                pattern,
                ReadMethods,
                (HttpContext http, string requested, MediaDelivery delivery, CancellationToken ct) =>
                    delivery.SegmentAsync(http, requested, ct))
            .AllowAnonymous();
    }

    private static void MapThumbnail(IEndpointRouteBuilder endpoints, string pattern)
    {
        endpoints.MapMethods(
                pattern,
                ReadMethods,
                (HttpContext http, string? id, MediaDelivery delivery, CancellationToken ct) =>
                    delivery.ThumbnailAsync(http, id, ct))
            .AllowAnonymous();
    }
}
