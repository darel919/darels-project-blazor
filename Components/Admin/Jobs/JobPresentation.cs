using System.Text.RegularExpressions;
using dpOnDotnet.Processing;

namespace dpOnDotnet.Components.Admin.Jobs;

public static class JobPresentation
{
    private static readonly Regex WordBoundary = new("(?<=[a-z])(?=[A-Z])");

    public static string StateLabel(JobState state) => WordBoundary.Replace(state.ToString(), " ").ToLowerInvariant();

    public static bool IsActive(JobState state) =>
        state is JobState.Uploading or JobState.Uploaded or JobState.Probing or JobState.Queued
            or JobState.Processing or JobState.Validating or JobState.CancelRequested;

    public static bool CanCancel(JobState state) => JobTransitions.CanMove(state, JobState.Canceled);

    public static bool CanRetry(JobState state) => state is JobState.Failed or JobState.Canceled;

    public static string SourceSummary(SourceInfo? source) => source is null
        ? "Not probed yet"
        : $"{source.Video.Width}x{source.Video.Height} {source.Video.Codec}, {HdrLabel(source.Video.Hdr)}, {AudioLabel(source)}, {source.DurationSeconds:0}s";

    public static string PresetSummary(EncodeChoices? choices) =>
        choices is { PresetNames.Count: > 0 } ? string.Join(", ", choices.PresetNames) : "-";

    public static string Progress(ProcessingJob job) => job.Progress is { } percent ? $"{percent:0}%" : "-";

    public static TimeSpan Elapsed(ProcessingJob job) => job.UpdatedAt - job.CreatedAt;

    private static string HdrLabel(HdrKind kind) => kind switch
    {
        HdrKind.Sdr => "SDR",
        HdrKind.Hdr10 => "HDR10",
        HdrKind.Hlg => "HLG",
        HdrKind.DolbyVision => "Dolby Vision",
        _ => "HDR type unknown",
    };

    private static string AudioLabel(SourceInfo source) =>
        source.Audio.Count == 0 ? "no audio" : $"{source.Audio[0].Codec} {source.Audio[0].Channels} ch";
}
