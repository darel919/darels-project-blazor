using System.Security.Claims;
using dpOnDotnet.Auth;
using Microsoft.AspNetCore.Authorization;

namespace dpOnDotnet.Components.Access;

public static class HiddenContentAccess
{
    public static async Task<bool> CanSeeHiddenAsync(this IAuthorizationService authorization, ClaimsPrincipal? user)
    {
        if (user is null)
        {
            return false;
        }

        var result = await authorization.AuthorizeAsync(user, Policies.Author);
        return result.Succeeded;
    }
}
