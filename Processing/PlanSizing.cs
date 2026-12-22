using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing;

public static class PlanSizing
{
    public const string SourceTierName = "source";
    private const int MaxPreselectedShortEdge = 1080;
    private const int MinimumDimension = 2;

    public static IReadOnlyList<OutputSize> Available(SourceInfo source, EncodingSettings settings)
    {
        var video = source.Video;
        var sourceShortEdge = SourceShortEdge(video);
        var enabled = settings.Presets.Where(preset => preset.Enabled).OrderBy(preset => preset.ShortEdge).ToList();
        var fitting = enabled.Where(preset => preset.ShortEdge <= sourceShortEdge).ToList();
        if (enabled.Count > 0 && enabled[0].ShortEdge > sourceShortEdge)
        {
            fitting.Add(enabled[0] with { Name = SourceTierName, ShortEdge = sourceShortEdge });
        }

        var preselectCeiling = Math.Min(settings.DefaultMaxShortEdge, MaxPreselectedShortEdge);
        var preselected = fitting.Where(preset => preset.ShortEdge <= preselectCeiling).ToList();
        var defaultPreset = preselected.LastOrDefault();
        return fitting.Select(preset => ToOutput(video, preset, preselected.Contains(preset), preset == defaultPreset)).ToList();
    }

    public static int SourceShortEdge(VideoStream video) => Math.Min(video.DisplayWidth, video.DisplayHeight) & ~1;

    public static (int Width, int Height) Dimensions(int displayWidth, int displayHeight, int shortEdge)
    {
        if (displayWidth >= displayHeight)
        {
            return (EvenFloor(shortEdge * (double)displayWidth / displayHeight), shortEdge);
        }

        return (shortEdge, EvenFloor(shortEdge * (double)displayHeight / displayWidth));
    }

    public static long EstimateBytes(IEnumerable<OutputSize> selected, IEnumerable<AudioRendition> audios, double durationSeconds)
    {
        var videoKbps = selected.Sum(size => (long)size.Preset.VideoBitrateKbps);
        var audioKbps = audios.Sum(audio => (long)audio.BitrateKbps);
        return (long)((videoKbps + audioKbps) * 125.0 * durationSeconds);
    }

    private static OutputSize ToOutput(VideoStream video, QualityPreset preset, bool selected, bool isDefault)
    {
        var (width, height) = Dimensions(video.DisplayWidth, video.DisplayHeight, preset.ShortEdge);
        return new OutputSize(preset.Name, width, height, preset, selected, isDefault);
    }

    private static int EvenFloor(double value) => Math.Max(MinimumDimension, (int)value & ~1);
}
