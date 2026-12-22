using dpOnDotnet.Data;
using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Processing.Jobs;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace dpOnDotnet.Tests;

internal sealed class JobStopHarness : IAsyncDisposable
{
    public const string ProjectId = "stop-project";
    public const string CategoryId = "stop-category";
    public const string Actor = "tester";
    private static readonly byte[] Content = Enumerable.Range(0, 4096).Select(index => (byte)index).ToArray();
    private readonly ServiceProvider services;

    private JobStopHarness(ServiceProvider services, BlockingPackager packager, IMediaStorage storage)
    {
        this.services = services;
        Packager = packager;
        Storage = storage;
    }

    public BlockingPackager Packager { get; }

    public IMediaStorage Storage { get; }

    public static async Task<JobStopHarness> CreateAsync(string root, CancellationToken ct)
    {
        var media = Path.Combine(root, "media");
        Directory.CreateDirectory(media);
        var database = new Database(Path.Combine(root, "dp.db"));
        await Migrations.ApplyAsync(database, ct);
        var storage = new MediaStorage(Options.Create(new StorageOptions { Root = media, MinimumFreeBytes = 0 }),
            new LocalMediaFiles(media), TimeProvider.System);
        var packager = new BlockingPackager();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(database);
        services.AddSingleton<IJobStore, SqliteJobStore>();
        services.AddSingleton<IProjectStore, SqliteProjectStore>();
        services.AddSingleton<ICategoryStore, SqliteCategoryStore>();
        services.AddSingleton<ISettingsStore, SqliteSettingsStore>();
        services.AddSingleton<IAuditLog, SqliteAuditLog>();
        services.AddSingleton<IMediaStorage>(storage);
        services.AddSingleton<IMediaProbe>(new StubProbe());
        services.AddSingleton<ICapabilityDetector>(new StubCapabilities());
        services.AddSingleton<IEncodePlanner, EncodePlanner>();
        services.AddSingleton<IHlsPackager>(packager);
        services.AddSingleton(new ProcessingOptions());
        services.AddDarelJobs();
        var provider = services.BuildServiceProvider();
        await SeedProjectAsync(database, ct);
        return new JobStopHarness(provider, packager, storage);
    }

    public T Get<T>() where T : notnull => services.GetRequiredService<T>();

    public JobWorker Worker() => services.GetServices<IHostedService>().OfType<JobWorker>().Single();

    public string StagingDirectory(string jobId) => Storage.StagingDirectory(jobId);

    public async Task<string> SubmitUploadAsync(CancellationToken ct)
    {
        var jobs = Get<IJobService>();
        var job = await jobs.CreateUploadAsync(
            new NewUpload(ProjectId, "Clip", "", CategoryId, "Author", DateTimeOffset.UnixEpoch, "clip.mp4", Content.Length),
            Actor, ct);
        await jobs.ReceiveAsync(job.Id, new MemoryStream(Content), Actor, ct);
        await jobs.SubmitAsync(job.Id, new EncodeChoices { PresetNames = ["720p"], IncludeOutro = false }, Actor, ct);
        return job.Id;
    }

    public async Task<ProcessingJob> WaitForStateAsync(string jobId, JobState state, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        while (true)
        {
            var job = await Get<IJobStore>().FindAsync(jobId, deadline.Token);
            if (job is { State: var current } && current == state)
            {
                return job;
            }

            await Task.Delay(20, deadline.Token);
        }
    }

    public Task<Project?> FindProjectAsync(CancellationToken ct) => Get<IProjectStore>().FindAsync(ProjectId, ct);

    public async ValueTask DisposeAsync()
    {
        await services.DisposeAsync();
        SqliteConnection.ClearAllPools();
    }

    private static async Task SeedProjectAsync(Database database, CancellationToken ct)
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await new SqliteCategoryStore(database, TimeProvider.System)
            .CreateAsync(new Category { Id = CategoryId, Title = "Stops", CreatedAt = now, UpdatedAt = now }, ct);
        await new SqliteProjectStore(database, TimeProvider.System)
            .CreateAsync(new Project { Id = ProjectId, Title = "Clip", CategoryIds = [CategoryId], CreatedAt = now, UpdatedAt = now }, ct);
    }

    internal sealed class BlockingPackager : IHlsPackager
    {
        private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Started => started.Task;

        public async Task<PackageResult> PackageAsync(PackageRequest request, Action<string, double?> progress, CancellationToken ct)
        {
            Directory.CreateDirectory(request.OutputDirectory);
            await File.WriteAllTextAsync(Path.Combine(request.OutputDirectory, "master.m3u8"), "#EXTM3U\n", ct);
            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, ct);
            return new PackageResult(0, 0, 0, []);
        }

        public Task CreateThumbnailAsync(string sourcePath, SourceInfo source, string outputPath, CancellationToken ct) =>
            Task.CompletedTask;
    }

    private sealed class StubProbe : IMediaProbe
    {
        private static readonly SourceInfo Source = new("mp4", 10, 4096,
            new VideoStream(0, "h264", 1920, 1080, 0, 1, 1, 1920, 1080, 30, 1, false, "yuv420p", 8, null, null, null, null,
                false, HdrKind.Sdr),
            [], []);

        public Task<SourceInfo> ProbeAsync(string path, CancellationToken ct) => Task.FromResult(Source);
    }

    private sealed class StubCapabilities : ICapabilityDetector
    {
        public Task<FfmpegCapabilities> GetAsync(CancellationToken ct) =>
            Task.FromResult(new FfmpegCapabilities("6", "6", new HashSet<string> { VideoEncoders.H264 }, new HashSet<string>()));
    }
}
