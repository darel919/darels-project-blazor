using System.Diagnostics;
using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Jobs;

public sealed record PlannedRun(SourceInfo Source, EncodePlan Plan, EncodingSettings Settings, List<string> Warnings);

public sealed class JobPipeline(IMediaStorage storage, ICapabilityDetector capabilities, IEncodePlanner planner, IHlsPackager packager,
    SourceVerifier verifier, OutputValidator validator, ThumbnailCreator thumbnails, AssetPublisher publisher, JobStateWriter writer,
    JobArtifacts artifacts, IProjectStore projects, ILogger<JobPipeline> log)
{
    private const string OutroMissingWarning = "The outro file was not found, so this video has no outro.";

    public async Task<ProcessingJob> RunAsync(ProcessingJob claimed, JobProgress progress, CancellationToken ct)
    {
        using var original = (claimed.SourcePath is { } key ? await storage.CheckoutAsync(key, ct) : null)
            ?? throw new JobFailure(SourceVerifier.MissingMessage);
        var run = await PlanAsync(claimed, original.Path, ct);
        var encoding = Stopwatch.StartNew();
        var result = await PackageAsync(claimed, original.Path, run, progress, ct);
        LogEncodeSpeed(claimed, run, result, encoding.Elapsed);
        var validating = await writer.ChangeAsync(claimed, JobState.Validating,
            job => job with { Stage = "Validating output", Progress = null }, ct);
        progress.Refresh(validating);
        var packaged = encoding.Elapsed;
        await validator.ValidateAsync(artifacts.StagingPath(claimed.Id), run.Plan, result, ct);
        await CreateThumbnailAsync(claimed, original.Path, run, ct);
        LogStages(claimed, packaged, encoding.Elapsed - packaged);
        return await PublishAsync(validating, run, result, ct);
    }

    private void LogEncodeSpeed(ProcessingJob job, PlannedRun run, PackageResult result, TimeSpan elapsed) =>
        log.LogInformation(
            "Job {JobId} encoded {MediaSeconds:F0}s of media in {ElapsedSeconds:F0}s ({Speed:F2}x, attempt {Attempt}) with {Encoders}.",
            job.Id, result.DurationSeconds, elapsed.TotalSeconds, result.DurationSeconds / Math.Max(elapsed.TotalSeconds, 0.001),
            job.Attempts, string.Join(',', run.Plan.Videos.Select(video => video.Encoder).Distinct()));

    private void LogStages(ProcessingJob job, TimeSpan packaging, TimeSpan checking) =>
        log.LogInformation(
            "Job {JobId} stages: packaging {PackagingSeconds:F0}s, validation and thumbnail {CheckingSeconds:F0}s, output {OutputBytes} bytes.",
            job.Id, packaging.TotalSeconds, checking.TotalSeconds,
            new DirectoryInfo(artifacts.StagingPath(job.Id)).EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length));

    private async Task<PlannedRun> PlanAsync(ProcessingJob job, string sourceFile, CancellationToken ct)
    {
        var settings = job.SettingsSnapshot ?? throw new JobFailure("This job has no settings snapshot. Retry from the upload page.");
        var choices = job.Choices ?? throw new JobFailure("This job has no selected options. Choose options and submit again.");
        var source = await verifier.VerifyAsync(job, sourceFile, ct);
        var caps = await capabilities.GetAsync(ct);
        var plan = planner.Plan(source, choices, settings, caps);
        return new PlannedRun(source, plan, settings, [.. plan.Warnings]);
    }

    private async Task<PackageResult> PackageAsync(ProcessingJob job, string sourceFile, PlannedRun run, JobProgress progress, CancellationToken ct)
    {
        using var outro = run.Plan.IncludeOutro ? await storage.CheckoutOutroAsync(run.Source.IsPortrait, ct) : null;
        if (run.Plan.IncludeOutro && outro is null)
        {
            run.Warnings.Add(OutroMissingWarning);
        }

        artifacts.DeleteStaging(job.Id);
        Directory.CreateDirectory(artifacts.StagingPath(job.Id));
        var request = new PackageRequest(sourceFile, run.Source, run.Plan, artifacts.StagingPath(job.Id), outro?.Path,
            run.Settings.JobTimeoutMinutes, run.Settings.FfmpegThreads);
        var result = await packager.PackageAsync(request, progress.Update, ct);
        run.Warnings.AddRange(result.Warnings);
        return result;
    }

    private async Task CreateThumbnailAsync(ProcessingJob job, string sourceFile, PlannedRun run, CancellationToken ct)
    {
        var warning = await thumbnails.CreateIfMissingAsync(job, sourceFile, run.Source, ct);
        if (warning is not null)
        {
            run.Warnings.Add(warning);
        }
    }

    private async Task<ProcessingJob> PublishAsync(ProcessingJob validating, PlannedRun run, PackageResult result, CancellationToken ct)
    {
        var asset = new PublishedAsset(result.DurationSeconds, result.Width, result.Height);
        var version = await publisher.PublishAsync(validating.ProjectId, validating.Id, artifacts.StagingPath(validating.Id), asset, ct);
        await projects.SetUploadStatusAsync(validating.ProjectId, "done", ct);
        var warnings = run.Warnings.ToList();
        return await writer.ChangeAsync(validating, JobState.Ready,
            job => job with
            {
                AssetVersion = version,
                Warnings = warnings,
                Stage = "Ready",
                Progress = null,
                Error = null,
            }, ct);
    }
}
