using System.ComponentModel.DataAnnotations;
using System.Globalization;
using dpOnDotnet.Media;
using Microsoft.Extensions.Options;
using dpOnDotnet.Processing;
using dpOnDotnet.Processing.Jobs;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class JobServiceTests : IDisposable
{
    private const string Actor = "tester";
    private const string ProjectId = "project-1";
    private static readonly byte[] Content = Enumerable.Range(0, 4096).Select(index => (byte)index).ToArray();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dp-jobs-" + Guid.NewGuid().ToString("N"));
    private readonly Harness _harness;

    public JobServiceTests()
    {
        _harness = new Harness(_root);
    }

    public void Dispose()
    {
        _harness.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task DuplicateFinalizeIsRejected()
    {
        var service = _harness.Get<IJobService>();
        var job = await CreateUploadAsync(Content.Length);

        var received = await service.ReceiveAsync(job.Id, new MemoryStream(Content), Actor, CancellationToken.None);

        Assert.Equal(JobState.AwaitingOptions, received.State);
        await Assert.ThrowsAsync<ConflictException>(
            () => service.ReceiveAsync(job.Id, new MemoryStream(Content), Actor, CancellationToken.None));
    }

    [Fact]
    public async Task WorkerLeavesJobsQueuedUntilStorageIsWritable()
    {
        var store = _harness.Get<IJobStore>();
        var job = await CreateUploadAsync(Content.Length);
        var received = await _harness.Get<IJobService>()
            .ReceiveAsync(job.Id, new MemoryStream(Content), Actor, CancellationToken.None);
        await store.SaveAsync(received with { State = JobState.Queued }, received.State, CancellationToken.None);
        _harness.Files.Writable = false;
        _harness.Clock.Advance(TimeSpan.FromMinutes(1));
        var worker = _harness.Get<IEnumerable<IHostedService>>().OfType<JobWorker>().Single();

        await worker.StartAsync(CancellationToken.None);
        var whileUnwritable = (await store.FindAsync(job.Id, CancellationToken.None))!.State;
        _harness.Files.Writable = true;
        _harness.Clock.Advance(TimeSpan.FromMinutes(1));
        _harness.Get<JobWakeSignal>().Notify();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while ((await store.FindAsync(job.Id, deadline.Token))!.State == JobState.Queued)
        {
            await Task.Delay(20, deadline.Token);
        }

        await worker.StopAsync(CancellationToken.None);
        Assert.Equal(JobState.Queued, whileUnwritable);
    }

    [Fact]
    public async Task OversizedUploadIsRejectedBeforeAnyJobIsCreated()
    {
        await Assert.ThrowsAsync<ValidationException>(() => CreateUploadAsync(FakeSettings.MaxUploadBytes + 1));

        Assert.Null(await _harness.Get<IJobStore>().ClaimNextAsync(CancellationToken.None));
        Assert.Empty(await _harness.Get<IJobStore>().ListAsync(10, CancellationToken.None));
    }

    [Fact]
    public async Task ShortUploadFailsAndNeverQueues()
    {
        var store = _harness.Get<IJobStore>();
        var job = await CreateUploadAsync(Content.Length);

        await Assert.ThrowsAsync<ValidationException>(() => _harness.Get<IJobService>()
            .ReceiveAsync(job.Id, new MemoryStream(Content[..^100]), Actor, CancellationToken.None));

        var failed = await store.FindAsync(job.Id, CancellationToken.None);
        Assert.Equal(JobState.Failed, failed!.State);
        Assert.Null(await store.ClaimNextAsync(CancellationToken.None));
    }

    [Fact]
    public async Task StorageFillingUpMidUploadStillCleansUpAndFailsTheJob()
    {
        var job = await CreateUploadAsync(Content.Length);
        var partPath = _harness.Storage.UploadPath(job.Id);
        _harness.Files.FillsUpAfterCopy = true;

        await Assert.ThrowsAsync<StorageUnavailableException>(() => _harness.Get<IJobService>()
            .ReceiveAsync(job.Id, new MemoryStream(Content), Actor, CancellationToken.None));

        var failed = await _harness.Get<IJobStore>().FindAsync(job.Id, CancellationToken.None);
        Assert.Equal(JobState.Failed, failed!.State);
        Assert.False(File.Exists(partPath));
    }

    [Fact]
    public async Task CancelStopsAJobAwaitingOptionsAndBlocksSubmit()
    {
        var service = _harness.Get<IJobService>();
        var job = await CreateUploadAsync(Content.Length);
        await service.ReceiveAsync(job.Id, new MemoryStream(Content), Actor, CancellationToken.None);

        await service.CancelAsync(job.Id, Actor, CancellationToken.None);

        var canceled = await _harness.Get<IJobStore>().FindAsync(job.Id, CancellationToken.None);
        Assert.Equal(JobState.Canceled, canceled!.State);
        await Assert.ThrowsAsync<ConflictException>(
            () => service.SubmitAsync(job.Id, new EncodeChoices(), Actor, CancellationToken.None));
    }

    [Fact]
    public async Task RestartReconciliationRecoversInterruptedJobs()
    {
        var store = _harness.Get<IJobStore>();
        var storage = _harness.Get<IMediaStorage>();
        await store.CreateAsync(NewJob("upload", JobState.Uploading), CancellationToken.None);
        await store.CreateAsync(NewJob("cancel", JobState.CancelRequested), CancellationToken.None);
        await store.CreateAsync(NewJob("processing", JobState.Processing), CancellationToken.None);
        Directory.CreateDirectory(storage.StagingDirectory("processing"));

        await _harness.Get<JobReconciler>().ReconcileAsync(DateTimeOffset.MaxValue, CancellationToken.None);

        var upload = await store.FindAsync("upload", CancellationToken.None);
        Assert.Equal(JobState.Failed, upload!.State);
        Assert.Equal("Upload interrupted, upload again", upload.Error);
        Assert.Equal(JobState.Canceled, (await store.FindAsync("cancel", CancellationToken.None))!.State);
        var requeued = await store.FindAsync("processing", CancellationToken.None);
        Assert.Equal(JobState.Queued, requeued!.State);
        Assert.Equal(1, requeued.Attempts);
        Assert.False(Directory.Exists(storage.StagingDirectory("processing")));
    }

    [Fact]
    public async Task RecoveryStopsAtTheAttemptLimit()
    {
        var store = _harness.Get<IJobStore>();
        await store.CreateAsync(NewJob("exhausted", JobState.Processing) with { Attempts = JobLimits.MaxRecoveryAttempts },
            CancellationToken.None);

        await _harness.Get<JobReconciler>().ReconcileAsync(DateTimeOffset.MaxValue, CancellationToken.None);

        var exhausted = await store.FindAsync("exhausted", CancellationToken.None);
        Assert.Equal(JobState.Failed, exhausted!.State);
    }

    [Fact]
    public async Task PublishedRunKeepsTheOriginalAndSetsAssetVersion()
    {
        var service = _harness.Get<IJobService>();
        var store = _harness.Get<IJobStore>();
        var job = await CreateUploadAsync(Content.Length);
        await service.ReceiveAsync(job.Id, new MemoryStream(Content), Actor, CancellationToken.None);
        await service.SubmitAsync(job.Id, new EncodeChoices(), Actor, CancellationToken.None);

        var claimed = await store.ClaimNextAsync(CancellationToken.None);
        await _harness.Get<JobRunner>().RunAsync(claimed!, CancellationToken.None);

        var ready = await store.FindAsync(job.Id, CancellationToken.None);
        Assert.Equal(JobState.Ready, ready!.State);
        Assert.Equal(1, ready.AssetVersion);
        var project = await _harness.Get<IProjectStore>().FindAsync(ProjectId, CancellationToken.None);
        Assert.Equal(1, project!.AssetVersion);
        using var original = await _harness.Storage.CheckoutAsync(ready.SourcePath!, CancellationToken.None);
        var digest = await FileDigest.ComputeAsync(original!.Path, CancellationToken.None);
        Assert.Equal(Content.Length, digest.Bytes);
        Assert.Equal(ready.SourceSha256, digest.Sha256);
        Assert.NotNull(_harness.Get<IMediaStorage>().ResolveAssetFile(ProjectId, 1, "master.m3u8"));
    }

    private Task<ProcessingJob> CreateUploadAsync(long size) =>
        _harness.Get<IJobService>().CreateUploadAsync(
            new NewUpload(ProjectId, "Clip", "", "cat", "Author", DateTimeOffset.UnixEpoch, "clip.mp4", size),
            Actor, CancellationToken.None);

    private static ProcessingJob NewJob(string id, JobState state) => new()
    {
        Id = id,
        ProjectId = "orphan-project",
        Owner = Actor,
        FileName = "clip.mp4",
        State = state,
        CreatedAt = DateTimeOffset.UnixEpoch,
        UpdatedAt = DateTimeOffset.UnixEpoch,
    };

    private sealed class Harness : IDisposable
    {
        public Harness(string root)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IJobStore>(new FakeJobStore());
            services.AddSingleton<IProjectStore>(new FakeProjectStore(ProjectId));
            services.AddSingleton<ICategoryStore>(new FakeCategoryStore());
            services.AddSingleton<ISettingsStore>(new FakeSettings());
            services.AddSingleton<IAuditLog>(new FakeAuditLog());
            Directory.CreateDirectory(root);
            Files = new FillingMediaFiles(root);
            Storage = new MediaStorage(Options.Create(new StorageOptions { Root = root, MinimumFreeBytes = 0 }), Files, Clock);
            services.AddSingleton<IMediaStorage>(Storage);
            services.AddSingleton<IMediaProbe>(new FakeProbe());
            services.AddSingleton<ICapabilityDetector>(new FakeCapabilities());
            services.AddSingleton<IEncodePlanner>(new FakePlanner());
            services.AddSingleton<IHlsPackager>(new FakePackager());
            services.AddSingleton(new ProcessingOptions());
            services.AddDarelJobs();
            Services = services.BuildServiceProvider();
        }

        private ServiceProvider Services { get; }

        public IMediaStorage Storage { get; }

        public FillingMediaFiles Files { get; private set; }

        public SteppingClock Clock { get; } = new();

        public T Get<T>() where T : notnull => Services.GetRequiredService<T>();

        public void Dispose() => Services.Dispose();
    }

    private sealed class FakeJobStore : IJobStore
    {
        private static readonly JobState[] Interrupted =
        [
            JobState.Uploading, JobState.Uploaded, JobState.Probing, JobState.Processing, JobState.Validating,
            JobState.CancelRequested,
        ];

        private readonly Dictionary<string, ProcessingJob> _jobs = [];

        public Task<ProcessingJob> CreateAsync(ProcessingJob job, CancellationToken ct)
        {
            _jobs[job.Id] = job;
            return Task.FromResult(job);
        }

        public Task<ProcessingJob?> FindAsync(string id, CancellationToken ct) =>
            Task.FromResult(_jobs.GetValueOrDefault(id));

        public Task<IReadOnlyList<ProcessingJob>> ListAsync(int limit, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ProcessingJob>>(_jobs.Values.Take(limit).ToList());

        public Task<IReadOnlyList<ProcessingJob>> ListForProjectAsync(string projectId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ProcessingJob>>(_jobs.Values.Where(job => job.ProjectId == projectId).ToList());

        public Task<ProcessingJob> SaveAsync(ProcessingJob job, JobState expectedState, CancellationToken ct)
        {
            if (!_jobs.TryGetValue(job.Id, out var current) || current.State != expectedState)
            {
                throw new ConflictException("The job changed while it was being saved.");
            }

            _jobs[job.Id] = job;
            return Task.FromResult(job);
        }

        public Task<bool> ReportProgressAsync(string id, string stage, double? progress, CancellationToken ct)
        {
            if (!_jobs.TryGetValue(id, out var job) || job.State != JobState.Processing)
            {
                return Task.FromResult(false);
            }

            _jobs[id] = job with { Stage = stage, Progress = progress };
            return Task.FromResult(true);
        }

        public Task<ProcessingJob?> ClaimNextAsync(CancellationToken ct)
        {
            var next = _jobs.Values.Where(job => job.State == JobState.Queued).OrderBy(job => job.CreatedAt).FirstOrDefault();
            if (next is null)
            {
                return Task.FromResult<ProcessingJob?>(null);
            }

            var claimed = next with { State = JobState.Processing };
            _jobs[next.Id] = claimed;
            return Task.FromResult<ProcessingJob?>(claimed);
        }

        public Task<IReadOnlyList<ProcessingJob>> ListInterruptedAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ProcessingJob>>(_jobs.Values.Where(job => Interrupted.Contains(job.State)).ToList());
    }

    private sealed class FakeProjectStore(string projectId) : IProjectStore
    {
        private readonly Dictionary<string, Project> _projects = new()
        {
            [projectId] = new Project { Id = projectId, Title = "Clip" },
        };

        public Task<Project?> FindAsync(string id, CancellationToken ct) => Task.FromResult(_projects.GetValueOrDefault(id));

        public Task<Project> CreateAsync(Project project, CancellationToken ct)
        {
            _projects[project.Id] = project;
            return Task.FromResult(project);
        }

        public Task<Project> UpdateAsync(Project project, CancellationToken ct)
        {
            _projects[project.Id] = project;
            return Task.FromResult(project);
        }

        public Task SetAssetAsync(string id, int assetVersion, double? durationSeconds, int? width, int? height, CancellationToken ct)
        {
            _projects[id] = _projects[id] with { AssetVersion = assetVersion, DurationSeconds = durationSeconds, Width = width, Height = height };
            return Task.CompletedTask;
        }

        public Task SetUploadStatusAsync(string id, string status, CancellationToken ct)
        {
            _projects[id] = _projects[id] with { UploadStatus = status };
            return Task.CompletedTask;
        }

        public Task<Page<Project>> ListAsync(ProjectQuery query, CancellationToken ct) => throw new NotSupportedException();

        public Task<Project?> FindByYouTubeIdAsync(string youTubeId, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> IsPubliclyVisibleAsync(string projectId, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<Project>> ListPublicForSitemapAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task ArchiveAsync(string id, int expectedVersion, CancellationToken ct) => throw new NotSupportedException();

        public Task IncrementViewsAsync(string id, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeCategoryStore : ICategoryStore
    {
        public Task<Category?> FindAsync(string id, CancellationToken ct) =>
            Task.FromResult<Category?>(id == "cat" ? new Category { Id = "cat", Title = "Category" } : null);

        public Task<IReadOnlyList<Category>> ListAsync(bool includeHidden, CancellationToken ct) => throw new NotSupportedException();

        public Task<Category> CreateAsync(Category category, CancellationToken ct) => throw new NotSupportedException();

        public Task<Category> UpdateAsync(Category category, CancellationToken ct) => throw new NotSupportedException();

        public Task ReorderAsync(IReadOnlyList<string> orderedIds, CancellationToken ct) => throw new NotSupportedException();

        public Task DeleteAsync(string id, int expectedVersion, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeSettings : ISettingsStore
    {
        public const long MaxUploadBytes = 1L << 20;

        private readonly VersionedSettings _current = new(1, new EncodingSettings { MaxUploadBytes = MaxUploadBytes }, Actor,
            DateTimeOffset.UnixEpoch);

        public Task<VersionedSettings> CurrentAsync(CancellationToken ct) => Task.FromResult(_current);

        public Task<IReadOnlyList<VersionedSettings>> HistoryAsync(int limit, CancellationToken ct) => throw new NotSupportedException();

        public Task<VersionedSettings> SaveAsync(EncodingSettings settings, int expectedVersion, string actor, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<VersionedSettings> RollbackAsync(int version, int expectedVersion, string actor, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed class FakeAuditLog : IAuditLog
    {
        public Task WriteAsync(string actor, string action, string target, string outcome, string? detail, CancellationToken ct) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<AuditEntry>> SearchAsync(AuditFilter filter, int limit, int offset, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<string>> OutcomesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }

    private sealed class FillingMediaFiles(string root) : IMediaFiles
    {
        private readonly LocalMediaFiles _files = new(root);

        public bool FillsUpAfterCopy { get; set; }

        public bool Writable { get; set; } = true;

        public string WorkRoot => _files.WorkRoot;

        public bool WorkIsOnTheStore => _files.WorkIsOnTheStore;

        public string? Unavailability() => _files.Unavailability();

        public MediaSpace Space() => _files.Space();

        public void VerifyWritable(string directoryKey)
        {
            if (!Writable)
            {
                throw new UnauthorizedAccessException();
            }

            _files.VerifyWritable(directoryKey);
        }

        public MediaFile? Find(string key) => _files.Find(key);

        public IReadOnlyList<MediaEntry> List(string directoryKey) => _files.List(directoryKey);

        public Stream OpenRead(MediaFile file) => _files.OpenRead(file);

        public Task<LocalCopy> CheckoutAsync(MediaFile file, CancellationToken ct) => _files.CheckoutAsync(file, ct);

        public Task<LocalCopy> KeepAsync(string localPath, string key, CancellationToken ct) => FillsUpAfterCopy
            ? throw new StorageUnavailableException("full")
            : _files.KeepAsync(localPath, key, ct);

        public Task PublishDirectoryAsync(string localDirectory, string key, CancellationToken ct) =>
            _files.PublishDirectoryAsync(localDirectory, key, ct);
    }

    private sealed class SteppingClock : TimeProvider
    {
        private long _offset;

        public void Advance(TimeSpan step) => _offset += (long)(step.TotalSeconds * TimestampFrequency);

        public override long GetTimestamp() => base.GetTimestamp() + _offset;
    }

    private sealed class FakeProbe : IMediaProbe
    {
        public static readonly SourceInfo Source = new("mp4", 10, 4096,
            new VideoStream(0, "h264", 1920, 1080, 0, 1, 1, 1920, 1080, 30, 1, false, "yuv420p", 8, null, null, null, null,
                false, HdrKind.Sdr),
            [], []);

        public Task<SourceInfo> ProbeAsync(string path, CancellationToken ct) => Task.FromResult(Source);
    }

    private sealed class FakeCapabilities : ICapabilityDetector
    {
        public Task<FfmpegCapabilities> GetAsync(CancellationToken ct) =>
            Task.FromResult(new FfmpegCapabilities("6", "6", new HashSet<string>(), new HashSet<string>()));
    }

    private sealed class FakePlanner : IEncodePlanner
    {
        public AvailableOptions Describe(SourceInfo source, EncodingSettings settings, FfmpegCapabilities capabilities) =>
            new([], false, null, [], new Dictionary<AudioMode, string>(), false, [], 0, [VideoCodecChoice.Compatible],
                new Dictionary<VideoCodecChoice, string>());

        public EncodePlan Plan(SourceInfo source, EncodeChoices choices, EncodingSettings settings, FfmpegCapabilities capabilities) =>
            new(
                [new VideoRendition("720p", 1280, 720, new QualityPreset("720p", 720, 2200, 2400, 4400, 128, true), false, "h264", "libx264")],
                [], [], false, false, 0, 30, 1, 6, choices.IncludeOutro, false, -16, []);
    }

    private sealed class FakePackager : IHlsPackager
    {
        private const string Master = "#EXTM3U\n#EXT-X-STREAM-INF:BANDWIDTH=2500000,RESOLUTION=1280x720\n720p.m3u8\n";
        private const string Rendition = "#EXTM3U\n#EXT-X-TARGETDURATION:6\n#EXTINF:6.0,\n720p_000.ts\n#EXT-X-ENDLIST\n";

        public async Task<PackageResult> PackageAsync(PackageRequest request, Action<string, double?> progress, CancellationToken ct)
        {
            Directory.CreateDirectory(request.OutputDirectory);
            progress("Packaging", 50);
            await File.WriteAllTextAsync(Path.Combine(request.OutputDirectory, "master.m3u8"), Master, ct);
            await File.WriteAllTextAsync(Path.Combine(request.OutputDirectory, "720p.m3u8"), Rendition, ct);
            await File.WriteAllBytesAsync(Path.Combine(request.OutputDirectory, "720p_000.ts"), new byte[] { 1, 2, 3 }, ct);
            return new PackageResult(10, 1280, 720, []);
        }

        public Task CreateThumbnailAsync(string sourcePath, SourceInfo source, string outputPath, CancellationToken ct) =>
            File.WriteAllBytesAsync(outputPath, new byte[] { 0xFF, 0xD8, 0xFF }, ct);
    }
}
