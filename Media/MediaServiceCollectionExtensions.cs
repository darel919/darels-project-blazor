using dpOnDotnet.Media.Smb;
using dpOnDotnet.Media.Thumbnails;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace dpOnDotnet.Media;

public static class MediaServiceCollectionExtensions
{
    private const int MinimumWorkerThreads = 64;

    public static IServiceCollection AddDarelMedia(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>().Bind(configuration.GetSection("Storage"));
        services.AddOptions<SmbOptions>().Bind(configuration.GetSection("Smb"));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(CreateFiles);
        services.AddSingleton<IMediaStorage, MediaStorage>();
        services.AddSingleton<MediaAccessGate>();
        services.AddSingleton<MediaDelivery>();
        services.AddSingleton<ProjectInventory>();
        services.AddHostedService<ThumbnailSync>();
        services.AddExceptionHandler<StorageUnavailableHandler>();
        return services;
    }

    private static IMediaFiles CreateFiles(IServiceProvider services)
    {
        var storage = services.GetRequiredService<IOptions<StorageOptions>>().Value;
        var smb = services.GetRequiredService<IOptions<SmbOptions>>().Value;
        var contentRoot = services.GetRequiredService<IHostEnvironment>().ContentRootPath;
        if (smb.Server.Length == 0)
        {
            return new LocalMediaFiles(Path.GetFullPath(Path.Combine(contentRoot, storage.Root)));
        }

        ReserveThreadsForBlockingShareCalls();
        return new SmbMediaFiles(smb, Path.GetFullPath(Path.Combine(contentRoot, storage.WorkDirectory)), services.GetRequiredService<TimeProvider>());
    }

    private static void ReserveThreadsForBlockingShareCalls()
    {
        ThreadPool.GetMinThreads(out var workers, out var completionPorts);
        ThreadPool.SetMinThreads(Math.Max(workers, MinimumWorkerThreads), completionPorts);
    }
}
