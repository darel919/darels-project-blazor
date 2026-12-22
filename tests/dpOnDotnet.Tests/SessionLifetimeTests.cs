using System.Security.Claims;
using dpOnDotnet.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class SessionLifetimeTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(AuthConstants.AbsoluteSessionHours + 1, true)]
    public async Task SessionsEndAfterTheAbsoluteLifetime(int hoursAgo, bool rejected)
    {
        var services = new ServiceCollection().AddSingleton<IAuthenticationService, SilentAuthentication>().BuildServiceProvider();
        var identity = new ClaimsIdentity([SessionLifetime.StartedClaim(DateTimeOffset.UtcNow.AddHours(-hoursAgo))], "test");
        var context = new CookieValidatePrincipalContext(
            new DefaultHttpContext { RequestServices = services },
            new AuthenticationScheme(AuthConstants.CookieScheme, null, typeof(CookieAuthenticationHandler)),
            new CookieAuthenticationOptions(),
            new AuthenticationTicket(new ClaimsPrincipal(identity), AuthConstants.CookieScheme));

        await SessionLifetime.EnforceAsync(context);

        Assert.Equal(rejected, context.Principal is null);
    }

    private sealed class SilentAuthentication : IAuthenticationService
    {
        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme) =>
            Task.FromResult(AuthenticateResult.NoResult());

        public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;

        public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;

        public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal,
            AuthenticationProperties? properties) => Task.CompletedTask;

        public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
    }
}
