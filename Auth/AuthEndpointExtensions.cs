using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace dpOnDotnet.Auth;

public static class AuthEndpointExtensions
{
    public static IEndpointRouteBuilder MapDarelAuth(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(AuthConstants.LoginPath, BeginSignIn);
        endpoints.MapPost(AuthConstants.LogoutPath, EndSession);
        return endpoints;
    }

    private static async Task<IResult> BeginSignIn(HttpContext context, IOptions<AuthOptions> auth, string? returnUrl)
    {
        if (!auth.Value.IsConfigured())
        {
            return AuthResponses.NotConfigured();
        }

        var properties = new AuthenticationProperties { RedirectUri = LocalReturnUrl.Resolve(returnUrl) };
        try
        {
            await context.ChallengeAsync(AuthConstants.OidcScheme, properties);
            return Results.Empty;
        }
        catch (Exception exception) when (AuthDiagnostics.IsProviderUnreachable(exception))
        {
            AuthDiagnostics.For(context).LogWarning("Sign-in provider unreachable at login.");
            return AuthResponses.ProviderUnavailable();
        }
    }

    private static async Task<IResult> EndSession(
        HttpContext context,
        IAntiforgery antiforgery,
        IOptions<AuthOptions> auth,
        IOptions<AuthSessionOptions> session)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
        {
            return Results.StatusCode(StatusCodes.Status400BadRequest);
        }

        var idToken = await context.GetTokenAsync(AuthConstants.IdTokenName);
        await context.SignOutAsync(AuthConstants.CookieScheme);
        if (!auth.Value.IsConfigured() || !session.Value.SingleSignOut)
        {
            return Results.Redirect(AuthConstants.HomePath);
        }

        return await SignOutAtProvider(context, idToken);
    }

    private static async Task<IResult> SignOutAtProvider(HttpContext context, string? idToken)
    {
        var properties = new AuthenticationProperties { RedirectUri = AuthConstants.HomePath };
        if (!string.IsNullOrEmpty(idToken))
        {
            properties.StoreTokens([new AuthenticationToken { Name = AuthConstants.IdTokenName, Value = idToken }]);
        }

        try
        {
            await context.SignOutAsync(AuthConstants.OidcScheme, properties);
            return Results.Empty;
        }
        catch (Exception exception) when (AuthDiagnostics.IsProviderUnreachable(exception))
        {
            AuthDiagnostics.For(context).LogWarning("Sign-in provider unreachable at logout; the local session was ended.");
            return Results.Redirect(AuthConstants.HomePath);
        }
    }
}
