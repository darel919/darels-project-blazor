using Microsoft.Extensions.DependencyInjection.Extensions;

namespace dpOnDotnet.Processing.Jobs;

public static class JobsModule
{
    public static IServiceCollection AddDarelJobs(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IJobEvents, JobEvents>();
        services.AddSingleton<JobWakeSignal>();
        services.AddSingleton<JobRunRegistry>();
        services.AddSingleton<JobArtifacts>();
        services.AddSingleton<StorageLayout>();
        services.AddSingleton<AssetPublisher>();
        services.AddSingleton<JobStateWriter>();
        services.AddSingleton<UploadIntake>();
        services.AddSingleton<SourceProbe>();
        services.AddSingleton<UploadReceiver>();
        services.AddSingleton<JobPlanning>();
        services.AddSingleton<JobLifecycle>();
        services.AddSingleton<IJobService, JobService>();
        services.AddSingleton<JobQueries>();
        services.AddSingleton<ThumbnailService>();
        services.AddSingleton<ThumbnailCreator>();
        services.AddSingleton<SourceVerifier>();
        services.AddSingleton<OutputValidator>();
        services.AddSingleton<JobPipeline>();
        services.AddSingleton<JobRunner>();
        services.AddSingleton<JobReconciler>();
        services.AddSingleton<StorageSweeper>();
        services.AddHostedService<JobWorker>();
        return services;
    }

    public static IEndpointRouteBuilder MapDarelJobs(this IEndpointRouteBuilder app)
    {
        app.MapJobEndpoints();
        app.MapThumbnailEndpoints();
        return app;
    }
}
