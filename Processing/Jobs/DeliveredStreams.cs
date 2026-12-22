using System.Globalization;
using System.Text.RegularExpressions;

namespace dpOnDotnet.Processing.Jobs;

public sealed record DeliveredStream(string Resolution, string Codecs, string Range, string FrameRate, double AverageMbps,
    double PeakMbps);

public static partial class DeliveredStreams
{
    private const string StreamInfoTag = "#EXT-X-STREAM-INF:";

    public static IReadOnlyList<DeliveredStream> Read(string masterText) =>
        masterText.Split('\n', StringSplitOptions.TrimEntries)
            .Where(line => line.StartsWith(StreamInfoTag, StringComparison.Ordinal))
            .Select(Parse)
            .ToList();

    private static DeliveredStream Parse(string line)
    {
        var values = AttributePattern().Matches(line[StreamInfoTag.Length..])
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value.Trim('"'), StringComparer.Ordinal);
        return new DeliveredStream(Text(values, "RESOLUTION"), Text(values, "CODECS"), Text(values, "VIDEO-RANGE"),
            Text(values, "FRAME-RATE"), Megabits(values, "AVERAGE-BANDWIDTH"), Megabits(values, "BANDWIDTH"));
    }

    private static string Text(Dictionary<string, string> values, string name) => values.GetValueOrDefault(name) ?? "";

    private static double Megabits(Dictionary<string, string> values, string name) =>
        double.TryParse(values.GetValueOrDefault(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var bits)
            ? bits / 1_000_000
            : 0;

    [GeneratedRegex("([A-Z-]+)=(\"[^\"]*\"|[^,]*)")]
    private static partial Regex AttributePattern();
}
