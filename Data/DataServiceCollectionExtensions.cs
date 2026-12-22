using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace dpOnDotnet.Data;

public static class DataServiceCollectionExtensions
{
    public static IServiceCollection AddDarelData(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DatabaseOptions>(configuration.GetSection("Database"));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new Database(provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.Path));
        services.AddSingleton<IProjectStore, SqliteProjectStore>();
        services.AddSingleton<ICategoryStore, SqliteCategoryStore>();
        services.AddSingleton<ISettingsStore, SqliteSettingsStore>();
        services.AddSingleton<IAuditLog, SqliteAuditLog>();
        services.AddSingleton<IJobStore, SqliteJobStore>();
        services.AddSingleton<RecommendationService>();
        services.AddSingleton<ViewCounter>();
        return services;
    }

    public static Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken ct) =>
        Migrations.ApplyAsync(services.GetRequiredService<Database>(), ct);
}
