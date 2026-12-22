using dpOnDotnet.Media;
using dpOnDotnet.Projects;
using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Seo;

public static class SeoEndpoints
{
    private const string SitemapContentType = "application/xml; charset=utf-8";
    private const string RobotsContentType = "text/plain; charset=utf-8";

    public static IEndpointRouteBuilder MapDarelSeo(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/sitemap.xml", SitemapAsync).AllowAnonymous();
        endpoints.MapGet("/robots.txt", (PublicOrigin origin) => Results.Text(RobotsText(origin), RobotsContentType)).AllowAnonymous();
        return endpoints;
    }

    private static async Task<IResult> SitemapAsync(
        HttpContext http,
        PublicOrigin origin,
        IProjectStore projects,
        ICategoryStore categories,
        IMediaStorage storage,
        ILoggerFactory loggers,
        CancellationToken ct)
    {
        if (!storage.IsMounted())
        {
            return ServiceUnavailableResult.Create(http);
        }

        try
        {
            var publicProjects = await projects.ListPublicForSitemapAsync(ct);
            var visibleCategories = await categories.ListAsync(false, ct);
            return Results.Bytes(SitemapDocument.Build(origin, visibleCategories, publicProjects, storage), SitemapContentType);
        }
        catch (Exception exception) when (exception is SqliteException or IOException)
        {
            loggers.CreateLogger("dpOnDotnet.Seo").LogWarning(exception, "Sitemap could not read the database.");
            return ServiceUnavailableResult.Create(http);
        }
    }

    private static string RobotsText(PublicOrigin origin) =>
        string.Join(
            '\n',
            "User-agent: *",
            "Disallow: /manage",
            "Disallow: /admin",
            "Disallow: /auth",
            "Disallow: /api",
            "Disallow: /search",
            string.Empty,
            $"Sitemap: {origin.Absolute("/sitemap.xml")}",
            string.Empty);
}
