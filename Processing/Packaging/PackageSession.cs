namespace dpOnDotnet.Processing.Packaging;

internal sealed class PackageSession
{
    private readonly List<string> warnings;

    private PackageSession(PackageRequest request, ProcessingOptions options, ProgressTracker progress, OutroInfo? outro,
        List<string> warnings)
    {
        this.warnings = warnings;
        Options = options;
        Progress = progress;
        Context = new EncodeContext(request.SourcePath, request.Source, outro, request.Plan, request.Threads, request.OutputDirectory);
        ProgramDuration = request.Source.DurationSeconds + (outro?.DurationSeconds ?? 0);
        RunTimeout = TimeSpan.FromMinutes(request.TimeoutMinutes);
    }

    public ProcessingOptions Options { get; }

    public ProgressTracker Progress { get; }

    public EncodeContext Context { get; }

    public EncodePlan Plan => Context.Plan;

    public IReadOnlyList<string> Warnings => warnings;

    public double ProgramDuration { get; }

    public TimeSpan RunTimeout { get; }

    public static async Task<PackageSession> StartAsync(PackageRequest request, ProcessingOptions options,
        Action<string, double?> report, CancellationToken ct)
    {
        var warnings = request.Plan.Warnings.ToList();
        OutroInfo? outro = null;
        if (request.Plan.IncludeOutro && request.OutroPath is { } outroPath)
        {
            outro = await OutroProbe.ProbeAsync(options, outroPath, request.Source, warnings, ct);
        }

        AddHdrWarnings(request, outro, warnings);
        var encodes = request.Plan.Videos.Count + request.Plan.Audios.Count + request.Plan.Subtitles.Count;
        return new PackageSession(request, options, new ProgressTracker(report, encodes), outro, warnings);
    }

    private static void AddHdrWarnings(PackageRequest request, OutroInfo? outro, List<string> warnings)
    {
        if (!request.Plan.Videos.Any(video => video.Hdr))
        {
            return;
        }

        if (outro is not null)
        {
            warnings.Add("The SDR outro is converted to HDR for HDR renditions, so its brightness is approximate.");
        }

        if (request.Source.Video.Hdr == HdrKind.Hdr10 && request.Source.Video.Metadata?.Mastering is null)
        {
            warnings.Add("The HDR10 source has no mastering display metadata, so HDR renditions carry none.");
        }
    }

    public void Warn(string message) => warnings.Add(message);

    public async Task EncodeAsync(IReadOnlyList<string> args, string stage, CancellationToken ct)
    {
        var result = await ProcessRunner.RunAsync(Options.FfmpegPath, args, Progress.LineHandler(stage, ProgramDuration),
            RunTimeout, ct);
        if (result.ExitCode != 0)
        {
            throw new UnsupportedMediaException(
                $"{stage} failed (ffmpeg exit code {result.ExitCode}): {SafeDiagnostics.Summarize(result.ErrorTail, SensitivePaths())}");
        }

        Progress.CompleteRun(stage);
    }

    public Task<ProcessResult> RunAsync(IReadOnlyList<string> args, CancellationToken ct) =>
        ProcessRunner.RunAsync(Options.FfmpegPath, args, null, RunTimeout, ct);

    private IEnumerable<string?> SensitivePaths() => new[] { Context.SourcePath, Context.OutputDirectory, Context.Outro?.Path };
}
