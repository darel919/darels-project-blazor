using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace dpOnDotnet.Auth;

internal sealed class OpenIdConnectEvents(string publicOrigin)
{
    private readonly string signInCallbackUri = publicOrigin + AuthConstants.SignInCallbackPath;
    private readonly string signOutCallbackUri = publicOrigin + AuthConstants.SignOutCallbackPath;

    public void Attach(OpenIdConnectOptions options)
    {
        options.Events.OnRedirectToIdentityProvider = RequireSignInCallbackUri;
        options.Events.OnRedirectToIdentityProviderForSignOut = AttachLogoutParameters;
        options.Events.OnTokenValidated = StoreSessionData;
        options.Events.OnRemoteFailure = HandleRemoteFailure;
    }

    private Task RequireSignInCallbackUri(RedirectContext context)
    {
        if (context.ProtocolMessage.RedirectUri == signInCallbackUri)
        {
            return Task.CompletedTask;
        }

        AuthDiagnostics.For(context.HttpContext).LogError("Sign-in callback host does not match PublicOrigin.");
        context.HandleResponse();
        return AuthResponses.OriginMismatch().ExecuteAsync(context.HttpContext);
    }

    private Task AttachLogoutParameters(RedirectContext context)
    {
        context.ProtocolMessage.PostLogoutRedirectUri = signOutCallbackUri;
        context.ProtocolMessage.IdTokenHint ??= context.Properties?.GetTokenValue(AuthConstants.IdTokenName);
        return Task.CompletedTask;
    }

    private static Task StoreSessionData(TokenValidatedContext context)
    {
        AddIssuerClaim(context);
        StartSession(context);
        StoreIdToken(context);
        return Task.CompletedTask;
    }

    private static void StartSession(TokenValidatedContext context) =>
        context.Principal?.Identities.FirstOrDefault()?.AddClaim(SessionLifetime.StartedClaim(DateTimeOffset.UtcNow));

    private static void AddIssuerClaim(TokenValidatedContext context)
    {
        var identity = context.Principal?.Identities.FirstOrDefault();
        var issuer = context.SecurityToken?.Issuer;
        if (identity is null || string.IsNullOrEmpty(issuer) || identity.HasClaim(claim => claim.Type == AuthConstants.IssuerClaim))
        {
            return;
        }

        identity.AddClaim(new Claim(AuthConstants.IssuerClaim, issuer));
    }

    private static void StoreIdToken(TokenValidatedContext context)
    {
        var idToken = context.TokenEndpointResponse?.IdToken;
        if (string.IsNullOrEmpty(idToken))
        {
            return;
        }

        context.Properties?.StoreTokens([new AuthenticationToken { Name = AuthConstants.IdTokenName, Value = idToken }]);
    }

    private static Task HandleRemoteFailure(RemoteFailureContext context)
    {
        context.HandleResponse();
        var http = context.HttpContext;
        if (AuthDiagnostics.IsProviderUnreachable(context.Failure))
        {
            AuthDiagnostics.For(http).LogWarning("Sign-in provider unreachable during callback.");
            return AuthResponses.ProviderUnavailable().ExecuteAsync(http);
        }

        AuthDiagnostics.For(http).LogWarning("Sign-in callback failed: {FailureType}", context.Failure?.GetType().Name);
        return AuthResponses.SignInFailed().ExecuteAsync(http);
    }
}
