using System.Security.Claims;
using System.Text.Json;

namespace dpOnDotnet.Auth;

internal static class RoleClaimValues
{
    public static IEnumerable<string> From(ClaimsPrincipal user, string claimType) =>
        user.FindAll(claimType).SelectMany(claim => Expand(claim.Value));

    private static IEnumerable<string> Expand(string value)
    {
        if (!value.TrimStart().StartsWith('['))
        {
            return [value];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(value) ?? [];
        }
        catch (JsonException)
        {
            return [value];
        }
    }
}
