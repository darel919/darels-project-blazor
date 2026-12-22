using System.Security.Claims;

namespace dpOnDotnet.Auth;

internal enum AccessLevel
{
    Author,
    SuperAdmin,
}

internal static class AccessRules
{
    public static bool Grants(ClaimsPrincipal user, AccessLevel level, AuthOptions options)
    {
        if (!options.IsConfigured() || user.Identity?.IsAuthenticated != true || !HasActor(user))
        {
            return false;
        }

        return level switch
        {
            AccessLevel.SuperAdmin => IsSuperAdmin(user, options),
            AccessLevel.Author => IsSuperAdmin(user, options) || IsAuthor(user, options),
            _ => false,
        };
    }

    private static bool IsSuperAdmin(ClaimsPrincipal user, AuthOptions options) =>
        options.SuperAdminSubjects.Contains(user.Actor()) || HasTrustedRole(user, options, options.SuperAdminRole);

    private static bool IsAuthor(ClaimsPrincipal user, AuthOptions options) =>
        options.AuthorSubjects.Contains(user.Actor()) || HasTrustedRole(user, options, options.AuthorRole);

    private static bool HasTrustedRole(ClaimsPrincipal user, AuthOptions options, string role) =>
        role.Length > 0
        && IssuedByAuthority(user, options.Authority)
        && RoleClaimValues.From(user, options.RoleClaim).Contains(role, StringComparer.Ordinal);

    private static bool IssuedByAuthority(ClaimsPrincipal user, string authority) =>
        string.Equals(
            user.FindFirstValue(AuthConstants.IssuerClaim)?.TrimEnd('/'),
            authority.TrimEnd('/'),
            StringComparison.Ordinal);

    private static bool HasActor(ClaimsPrincipal user) =>
        user.FindFirstValue(AuthConstants.IssuerClaim) is not null
        && user.FindFirstValue(AuthConstants.SubjectClaim) is not null;
}
