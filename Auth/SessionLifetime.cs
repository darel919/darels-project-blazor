using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace dpOnDotnet.Auth;

internal static class SessionLifetime
{
    private static readonly TimeSpan Absolute = TimeSpan.FromHours(AuthConstants.AbsoluteSessionHours);

    public static Claim StartedClaim(DateTimeOffset startedAt) =>
        new(AuthConstants.SessionStartedClaim, startedAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));

    public static async Task EnforceAsync(CookieValidatePrincipalContext context)
    {
        if (IsWithinLifetime(context.Principal, DateTimeOffset.UtcNow))
        {
            return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(AuthConstants.CookieScheme);
    }

    private static bool IsWithinLifetime(ClaimsPrincipal? principal, DateTimeOffset now) =>
        principal?.FindFirstValue(AuthConstants.SessionStartedClaim) is { } text
        && long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
        && now - DateTimeOffset.FromUnixTimeSeconds(seconds) < Absolute;
}
