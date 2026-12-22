using Microsoft.Extensions.Options;

namespace dpOnDotnet.Processing;

public static class ProcessingServiceCollectionExtensions
{
    public static IServiceCollection AddDarelProcessing(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ProcessingOptions>(configuration.GetSection("Processing"));
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<ProcessingOptions>>().Value);
        services.AddSingleton<IMediaProbe, FfprobeMediaProbe>();
        services.AddSingleton<ICapabilityDetector, CapabilityDetector>();
        services.AddSingleton<IEncodePlanner, EncodePlanner>();
        services.AddSingleton<IHlsPackager, HlsPackager>();
        return services;
    }
}
