namespace dpOnDotnet.Seo;

public static class SeoServiceCollectionExtensions
{
    public static IServiceCollection AddDarelSeo(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        var configured = configuration["PublicOrigin"];
        if (string.IsNullOrWhiteSpace(configured) && environment.IsProduction())
        {
            throw new InvalidOperationException("PublicOrigin must be set in Production.");
        }

        var origin = string.IsNullOrWhiteSpace(configured) ? PublicOrigin.DefaultValue : configured;
        services.AddSingleton(new PublicOrigin(origin));
        return services;
    }
}
