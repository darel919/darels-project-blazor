using System.Globalization;

namespace dpOnDotnet.Processing.Packaging;

internal sealed class ProgressTracker(Action<string, double?> report, int totalRuns)
{
    private const string OutTimePrefix = "out_time_us=";
    private const double MaxBeforeCompletion = 99.0;

    private int completedRuns;
    private double reported;

    public Action<string> LineHandler(string stage, double expectedSeconds) => line =>
    {
        if (expectedSeconds > 0 && TryParseOutTime(line, out var seconds))
        {
            Publish(stage, Math.Min(seconds / expectedSeconds, 1.0));
        }
    };

    public void CompleteRun(string stage)
    {
        completedRuns++;
        Publish(stage, 0);
    }

    public void Publish(string stage, double fraction)
    {
        var overall = Math.Min(MaxBeforeCompletion, 100.0 * (completedRuns + fraction) / Math.Max(totalRuns, 1));
        if (overall > reported)
        {
            reported = overall;
            report(stage, Math.Round(overall, 1));
        }
    }

    public static bool TryParseOutTime(string line, out double seconds)
    {
        seconds = 0;
        if (!line.StartsWith(OutTimePrefix, StringComparison.Ordinal)
            || !long.TryParse(line.AsSpan(OutTimePrefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var micros))
        {
            return false;
        }

        seconds = micros / 1_000_000.0;
        return true;
    }
}
