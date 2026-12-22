using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace dpOnDotnet.Auth;

internal static class OpenIdConnectSetup
{
    public static void Configure(OpenIdConnectOptions options, AuthOptions auth, string publicOrigin)
    {
        options.Authority = auth.Authority;
        options.ClientId = auth.ClientId;
        if (auth.ClientSecret.Length > 0)
        {
            options.ClientSecret = auth.ClientSecret;
        }

        options.RequireHttpsMetadata = auth.RequireHttpsMetadata;
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.SaveTokens = false;
        options.GetClaimsFromUserInfoEndpoint = true;
        options.ClaimActions.Remove(AuthConstants.IssuerClaim);
        options.MapInboundClaims = false;
        options.SignInScheme = AuthConstants.CookieScheme;
        options.CallbackPath = AuthConstants.SignInCallbackPath;
        options.SignedOutCallbackPath = AuthConstants.SignOutCallbackPath;
        options.BackchannelTimeout = TimeSpan.FromSeconds(AuthConstants.BackchannelTimeoutSeconds);
        ConfigureScopes(options, auth.Scopes);
        ConfigureTokenValidation(options, auth.ClientId);
        new OpenIdConnectEvents(publicOrigin).Attach(options);
    }

    private static void ConfigureScopes(OpenIdConnectOptions options, IEnumerable<string> scopes)
    {
        options.Scope.Clear();
        foreach (var scope in scopes.Prepend(AuthConstants.OpenIdScope).Distinct(StringComparer.Ordinal))
        {
            options.Scope.Add(scope);
        }
    }

    private static void ConfigureTokenValidation(OpenIdConnectOptions options, string clientId)
    {
        var parameters = options.TokenValidationParameters;
        parameters.ValidateIssuer = true;
        parameters.ValidateAudience = true;
        parameters.ValidAudience = clientId;
        parameters.ValidateLifetime = true;
        parameters.ValidateIssuerSigningKey = true;
    }
}
