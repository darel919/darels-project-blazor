using Microsoft.AspNetCore.Http;

namespace dpOnDotnet.Auth;

internal static class AuthResponses
{
    public static IResult NotConfigured() =>
        Text("Sign-in is not configured", StatusCodes.Status503ServiceUnavailable);

    public static IResult ProviderUnavailable() =>
        Text("Sign-in provider is unavailable. Try again later.", StatusCodes.Status503ServiceUnavailable);

    public static IResult SignInFailed() =>
        Text("Sign-in could not be completed. Start sign-in again.", StatusCodes.Status400BadRequest);

    public static IResult OriginMismatch() =>
        Text("Sign-in origin does not match PublicOrigin.", StatusCodes.Status500InternalServerError);

    public static bool IsApiRequest(HttpContext context) =>
        context.Request.Path.StartsWithSegments(AuthConstants.ApiPathPrefix, StringComparison.OrdinalIgnoreCase);

    private static IResult Text(string message, int statusCode) =>
        Results.Text(message, AuthConstants.PlainTextContentType, statusCode: statusCode);
}
