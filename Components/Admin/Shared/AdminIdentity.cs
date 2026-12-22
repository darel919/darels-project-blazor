using dpOnDotnet.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;

namespace dpOnDotnet.Components.Admin.Shared;

public static class AdminIdentity
{
    public static async Task<string> RequireSuperAdminAsync(AuthenticationStateProvider provider, IAuthorizationService authorization)
    {
        var user = (await provider.GetAuthenticationStateAsync()).User;
        var decision = await authorization.AuthorizeAsync(user, Policies.SuperAdmin);
        if (!decision.Succeeded)
        {
            throw new UnauthorizedAccessException("Superadmin access is required.");
        }

        return user.Actor();
    }
}
