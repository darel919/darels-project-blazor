using dpOnDotnet.Processing;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Components.Admin.EncodingConfig;

public sealed record SamplePreview(string Label, AvailableOptions? Options, string? Unavailable);

public static class EncodingPreview
{
    public static IReadOnlyList<SamplePreview> Build(IEncodePlanner planner, EncodingSettings settings, FfmpegCapabilities? capabilities) =>
        SampleSources.All.Select(sample => Describe(planner, sample, settings, capabilities)).ToList();

    private static SamplePreview Describe(IEncodePlanner planner, SampleSource sample, EncodingSettings settings, FfmpegCapabilities? capabilities) =>
        capabilities is null
            ? new SamplePreview(sample.Label, null, "FFmpeg was not detected, so author choices cannot be evaluated.")
            : new SamplePreview(sample.Label, planner.Describe(sample.Source, settings, capabilities), null);
}
