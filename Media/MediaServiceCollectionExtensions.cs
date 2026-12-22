using Microsoft.Extensions.Options;

namespace dpOnDotnet.Media;

public static class MediaServiceCollectionExtensions
{
    public static IServiceCollection AddDarelMedia(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>().Bind(configuration.GetSection("Storage"));
        services.AddSingleton<IMediaStorage, FileSystemMediaStorage>();
        services.AddSingleton<MediaAccessGate>();
        services.AddSingleton<MediaDelivery>();
        services.AddSingleton<ProjectInventory>();
        return services;
    }
}
