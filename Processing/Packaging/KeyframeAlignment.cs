using System.Globalization;

namespace dpOnDotnet.Processing.Packaging;

internal static class KeyframeAlignment
{
    private const double ToleranceFrames = 3;

    public static bool TryParse(string line, out double time)
    {
        time = 0;
        var comma = line.IndexOf(',');
        return comma > 0
            && line.AsSpan(comma + 1).Contains('K')
            && double.TryParse(line.AsSpan(0, comma), NumberStyles.Float, CultureInfo.InvariantCulture, out time);
    }

    public static void Verify(IReadOnlyList<double> keyframes, IReadOnlyList<double> durations, double frameSeconds)
    {
        OutputCheck.That(keyframes.Count > 0, "No keyframes were found in a video rendition.");
        var sorted = keyframes.Order().ToList();
        var tolerance = ToleranceFrames * frameSeconds;
        var boundary = sorted[0];
        for (var index = 0; index < durations.Count - 1; index++)
        {
            boundary += durations[index];
            OutputCheck.That(Distance(sorted, boundary) <= tolerance, "A video segment does not start on a keyframe.");
        }
    }

    private static double Distance(List<double> sorted, double target)
    {
        var index = sorted.BinarySearch(target);
        if (index >= 0)
        {
            return 0;
        }

        var next = ~index;
        var best = double.PositiveInfinity;
        if (next < sorted.Count)
        {
            best = Math.Min(best, sorted[next] - target);
        }

        if (next > 0)
        {
            best = Math.Min(best, target - sorted[next - 1]);
        }

        return best;
    }
}
