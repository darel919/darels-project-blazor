using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace dpOnDotnet.Auth;

internal static class AccessPolicyRegistration
{
    public static IServiceCollection AddDarelAccessPolicies(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationHandler, AccessRequirementHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Author, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new AccessRequirement(AccessLevel.Author)))
            .AddPolicy(Policies.SuperAdmin, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new AccessRequirement(AccessLevel.SuperAdmin)));
        return services;
    }
}
