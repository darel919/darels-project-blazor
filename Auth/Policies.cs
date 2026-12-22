using System.Security.Claims;

namespace dpOnDotnet.Auth;

public sealed class AuthOptions
{
    public string Authority { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string[] Scopes { get; set; } = ["openid", "profile", "email"];
    public string RoleClaim { get; set; } = "roles";
    public string SuperAdminRole { get; set; } = "";
    public string AuthorRole { get; set; } = "";
    public string[] SuperAdminSubjects { get; set; } = [];
    public string[] AuthorSubjects { get; set; } = [];
    public bool RequireHttpsMetadata { get; set; } = true;
}

public static class Policies
{
    public const string Author = "Author";
    public const string SuperAdmin = "SuperAdmin";

    public static string Actor(this ClaimsPrincipal user) =>
        user.FindFirstValue("iss") is { } issuer && user.FindFirstValue("sub") is { } subject
            ? $"{issuer}|{subject}"
            : "anonymous";
}
