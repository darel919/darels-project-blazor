using Microsoft.Net.Http.Headers;

namespace dpOnDotnet.Media;

public static class ServiceUnavailableResult
{
    private const string RetryAfterSeconds = "30";

    public static IResult Create(HttpContext http)
    {
        http.Response.Headers[HeaderNames.RetryAfter] = RetryAfterSeconds;
        http.Response.Headers[HeaderNames.CacheControl] = "no-store";
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
}
