using dpOnDotnet.Auth;

namespace dpOnDotnet.Processing.Jobs;

public static class ThumbnailEndpoints
{
    public static void MapThumbnailEndpoints(this IEndpointRouteBuilder app) =>
        app.MapPut("/api/projects/{id}/thumbnail", SetThumbnailAsync)
            .RequireAuthorization(Policies.Author)
            .AddEndpointFilter(JobFilters.MapProblemsAsync)
            .AddEndpointFilter(JobFilters.RequireAntiforgeryAsync);

    private static async Task<IResult> SetThumbnailAsync(string id, HttpContext http, ThumbnailService thumbnails, CancellationToken ct)
    {
        await thumbnails.SetAsync(id, http.Request.Body, http.User.Actor(), ct);
        return TypedResults.NoContent();
    }
}
