using dpOnDotnet.Components.Admin.EncodingConfig;

namespace dpOnDotnet.Components.Admin;

public static class AdminServices
{
    public static IServiceCollection AddDarelAdmin(this IServiceCollection services)
    {
        services.AddScoped<EncodingSubmission>();
        return services;
    }
}
