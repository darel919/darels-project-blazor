using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace dpOnDotnet.Auth;

internal sealed class AccessRequirement(AccessLevel level) : IAuthorizationRequirement
{
    public AccessLevel Level { get; } = level;
}

internal sealed class AccessRequirementHandler(IOptions<AuthOptions> auth) : AuthorizationHandler<AccessRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AccessRequirement requirement)
    {
        if (AccessRules.Grants(context.User, requirement.Level, auth.Value))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
