using dpOnDotnet;
using dpOnDotnet.Auth;
using dpOnDotnet.Components;
using dpOnDotnet.Components.Admin;
using dpOnDotnet.Data;
using dpOnDotnet.Health;
using dpOnDotnet.Import;
using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Processing.Jobs;
using dpOnDotnet.Seo;

if (args is ["healthcheck", ..])
{
    return await HealthProbe.RunAsync(args);
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents();
builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");
builder.Services.AddProblemDetails();
builder.Services.AddResponseCompression(options => options.EnableForHttps = false);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDarelHosting(builder.Configuration);
builder.Services.AddDarelData(builder.Configuration);
builder.Services.AddDarelMedia(builder.Configuration);
builder.Services.AddDarelSeo(builder.Configuration, builder.Environment);
builder.Services.AddDarelAuth(builder.Configuration, builder.Environment);
builder.Services.AddDarelProcessing(builder.Configuration);
builder.Services.AddDarelJobs();
builder.Services.AddDarelAdmin();

var importing = args is ["import", ..];
if (importing)
{
    builder.Services.RemoveHostedWorkers();
}

var app = builder.Build();
await app.Services.InitializeDatabaseAsync(app.Lifetime.ApplicationStopping);
if (importing)
{
    return await ImportCommand.RunAsync(args[1..], app.Services, app.Lifetime.ApplicationStopping);
}

await app.Services.ImportOnFirstStartAsync(app.Configuration, app.Lifetime.ApplicationStopping);

app.UseDarelPipeline();
app.MapStaticAssets();
app.MapDarelAuth();
app.MapDarelMedia();
app.MapPlaybackErrors();
app.MapDarelHealth();
app.MapDarelSeo();
app.MapDarelSuggest();
app.MapDarelJobs();
app.MapRazorComponents<App>();
await app.RunAsync();
return 0;
