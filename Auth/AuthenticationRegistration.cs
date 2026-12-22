using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;

namespace dpOnDotnet.Auth;

internal static class AuthenticationRegistration
{
    public static IServiceCollection AddDarelAuthentication(this IServiceCollection services, AuthOptions auth, string? publicOrigin)
    {
        var enabled = auth.IsConfigured();
        var builder = services.AddAuthentication(options =>
            {
                options.DefaultScheme = AuthConstants.CookieScheme;
                options.DefaultChallengeScheme = AuthConstants.CookieScheme;
                options.DefaultSignOutScheme = AuthConstants.CookieScheme;
            })
            .AddCookie(AuthConstants.CookieScheme, cookie => CookieSessionOptions.Configure(cookie, enabled));

        if (!enabled)
        {
            return services;
        }

        RequireAbsoluteUri(auth.Authority, "Auth:Authority");
        var origin = RequireOrigin(publicOrigin);
        builder.AddOpenIdConnect(AuthConstants.OidcScheme, oidc => OpenIdConnectSetup.Configure(oidc, auth, origin));
        return services;
    }

    private static void RequireAbsoluteUri(string value, string key)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out _))
        {
            throw new InvalidOperationException($"{key} must be an absolute URL when sign-in is configured.");
        }
    }

    private static string RequireOrigin(string? publicOrigin)
    {
        if (!Uri.TryCreate(publicOrigin, UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException($"{AuthConstants.PublicOriginKey} must be an absolute URL when sign-in is configured.");
        }

        return uri.GetLeftPart(UriPartial.Authority);
    }
}
