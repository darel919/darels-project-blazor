using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace dpOnDotnet.Auth;

internal static class CookieSessionOptions
{
    public static void Configure(CookieAuthenticationOptions options, bool enabled)
    {
        options.Cookie.Name = AuthConstants.CookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.IsEssential = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(AuthConstants.SessionHours);
        options.SlidingExpiration = true;
        options.LoginPath = AuthConstants.LoginPath;
        options.AccessDeniedPath = AuthConstants.AccessDeniedPath;
        options.ReturnUrlParameter = AuthConstants.ReturnUrlParameter;
        options.Events.OnValidatePrincipal = SessionLifetime.EnforceAsync;
        options.Events.OnRedirectToLogin = context => RedirectToLogin(context, enabled);
        options.Events.OnRedirectToAccessDenied = context => RedirectToAccessDenied(context, enabled);
    }

    private static async Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context, bool enabled)
    {
        var http = context.HttpContext;
        if (!enabled)
        {
            await AuthResponses.NotConfigured().ExecuteAsync(http);
            return;
        }

        if (AuthResponses.IsApiRequest(http))
        {
            http.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        http.Response.Redirect(context.RedirectUri);
    }

    private static async Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context, bool enabled)
    {
        var http = context.HttpContext;
        if (!enabled)
        {
            await AuthResponses.NotConfigured().ExecuteAsync(http);
            return;
        }

        AuthDiagnostics.For(http).LogWarning("Access denied for {Path}", http.Request.Path.Value);
        if (AuthResponses.IsApiRequest(http))
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        http.Response.Redirect(context.RedirectUri);
    }
}
