using System.Net;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;

namespace dpOnDotnet;

public static class Hosting
{
    public static IServiceCollection AddDarelHosting(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            foreach (var proxy in Entries(configuration, "Proxy:KnownProxies"))
            {
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }

            foreach (var network in Entries(configuration, "Proxy:KnownNetworks"))
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });
        services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(30));
        return services;
    }

    private static IEnumerable<string> Entries(IConfiguration configuration, string key) =>
        (configuration.GetSection(key).Get<string[]>() ?? []).Where(entry => !string.IsNullOrWhiteSpace(entry));

    public static void RemoveHostedWorkers(this IServiceCollection services)
    {
        var workers = services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType?.Namespace?.StartsWith("dpOnDotnet", StringComparison.Ordinal) == true).ToList();
        foreach (var worker in workers)
        {
            services.Remove(worker);
        }
    }

    public static WebApplication UseDarelPipeline(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UsePublicHttpsScheme();
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
            app.UseHsts();
        }

        app.UseResponseCompression();
        app.Use(AddSecurityHeaders(app.Configuration));
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        app.Use(SkipStatusPagesForMachineRequests);
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        return app;
    }

    private static void UsePublicHttpsScheme(this WebApplication app)
    {
        if (!Uri.TryCreate(app.Configuration["PublicOrigin"], UriKind.Absolute, out var origin) || origin.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        app.Use((context, next) =>
        {
            if (string.Equals(context.Request.Host.Value, origin.Authority, StringComparison.OrdinalIgnoreCase))
            {
                context.Request.Scheme = Uri.UriSchemeHttps;
            }

            return next(context);
        });
    }

    private static Task SkipStatusPagesForMachineRequests(HttpContext context, RequestDelegate next)
    {
        if (IsMachineRequest(context.Request.Path) && context.Features.Get<IStatusCodePagesFeature>() is { } statusPages)
        {
            statusPages.Enabled = false;
        }

        return next(context);
    }

    private static bool IsMachineRequest(PathString path)
    {
        string[] machinePaths = ["/api", "/media", "/watch/segment", "/dp", "/thumb", "/health"];
        return machinePaths.Any(prefix => path.StartsWithSegments(prefix));
    }

    private static Func<HttpContext, RequestDelegate, Task> AddSecurityHeaders(IConfiguration configuration)
    {
        var analytics = !string.IsNullOrEmpty(configuration["Analytics:MeasurementId"]);
        var scripts = analytics ? "'self' https://www.googletagmanager.com" : "'self'";
        var connections = analytics ? "'self' https://*.google-analytics.com https://*.googletagmanager.com" : "'self'";
        var policy = "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'self'; form-action 'self' https:; "
            + $"script-src {scripts}; connect-src {connections}; img-src 'self' data: blob: https://i.ytimg.com; "
            + "media-src 'self' blob:; worker-src 'self' blob:; frame-src https://www.youtube-nocookie.com; style-src 'self'";
        var playerPolicy = policy + " 'unsafe-inline'";
        return async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = HostsPlayer(context.Request.Path) ? playerPolicy : policy;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers.XFrameOptions = "SAMEORIGIN";
            context.Response.OnStarting(() => KeepPersonalResponsesPrivate(context));
            await next(context);
        };
    }

    private static Task KeepPersonalResponsesPrivate(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true && !IsMediaRequest(context.Request.Path))
        {
            context.Response.Headers.CacheControl = "private, no-store";
            context.Response.Headers.Append("Vary", "Cookie");
        }

        return Task.CompletedTask;
    }

    private static bool IsMediaRequest(PathString path)
    {
        string[] mediaPaths = ["/media", "/watch/segment", "/dp", "/thumb"];
        return mediaPaths.Any(prefix => path.StartsWithSegments(prefix));
    }

    private static bool HostsPlayer(PathString path)
    {
        string[] playerPaths = ["/watch", "/manage/content/edit"];
        return playerPaths.Any(page => path.Equals(page, StringComparison.OrdinalIgnoreCase));
    }
}
