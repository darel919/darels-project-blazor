using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace dpOnDotnet.Auth;

public static class AuthServiceExtensions
{
    public static IServiceCollection AddDarelAuth(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        var section = configuration.GetSection(AuthConstants.ConfigurationSection);
        var auth = section.Get<AuthOptions>() ?? new AuthOptions();
        services.Configure<AuthOptions>(section);
        services.Configure<AuthSessionOptions>(section);
        services.AddDarelDataProtection(configuration, environment);
        services.AddAntiforgery();
        services.AddDarelAuthentication(auth, configuration[AuthConstants.PublicOriginKey]);
        services.AddDarelAccessPolicies();
        return services;
    }
}
