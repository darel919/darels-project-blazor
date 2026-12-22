using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace dpOnDotnet.Auth;

internal static class AuthConstants
{
    public const string ConfigurationSection = "Auth";
    public const string PublicOriginKey = "PublicOrigin";
    public const string DataProtectionKeysPathKey = "DataProtection:KeysPath";
    public const string DataProtectionDefaultKeysPath = ".data/keys";
    public const string ApplicationName = "dpOnDotnet";
    public const string CookieName = "__Host-dp.Auth";
    public static readonly string CookieScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    public static readonly string OidcScheme = OpenIdConnectDefaults.AuthenticationScheme;
    public const string LoginPath = "/auth/login";
    public const string LogoutPath = "/auth/logout";
    public const string AccessDeniedPath = "/unauthorized";
    public const string SignInCallbackPath = "/signin-oidc";
    public const string SignOutCallbackPath = "/signout-callback-oidc";
    public const string ApiPathPrefix = "/api";
    public const string ReturnUrlParameter = "returnUrl";
    public const string IssuerClaim = "iss";
    public const string SessionStartedClaim = "dp_session_started";
    public const string SubjectClaim = "sub";
    public const string IdTokenName = "id_token";
    public const string PlainTextContentType = "text/plain; charset=utf-8";
    public const string HomePath = "/";
    public const string OpenIdScope = "openid";
    public const int SessionHours = 8;
    public const int AbsoluteSessionHours = 24;
    public const int BackchannelTimeoutSeconds = 10;
}
