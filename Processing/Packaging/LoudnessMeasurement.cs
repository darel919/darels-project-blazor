using System.Globalization;
using System.Text.Json;

namespace dpOnDotnet.Processing.Packaging;

internal sealed record LoudnessMeasurement(double InputI, double InputTp, double InputLra, double InputThresh, double TargetOffset)
{
    private const double TruePeakDb = -1.5;
    private const double LoudnessRangeLu = 11;

    public static string MeasureFilter(double targetLufs) => $"loudnorm={Target(targetLufs)}:print_format=json";

    public string Filter(double targetLufs) =>
        $"loudnorm={Target(targetLufs)}:measured_I={Format(InputI)}:measured_TP={Format(InputTp)}" +
        $":measured_LRA={Format(InputLra)}:measured_thresh={Format(InputThresh)}:offset={Format(TargetOffset)}:linear=true";

    public static LoudnessMeasurement? Parse(string log)
    {
        var start = log.IndexOf('{');
        var end = log.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(log[start..(end + 1)]);
            var root = document.RootElement;
            var values = new[]
            {
                Read(root, "input_i"), Read(root, "input_tp"), Read(root, "input_lra"), Read(root, "input_thresh"),
                Read(root, "target_offset"),
            };
            return values.All(double.IsFinite)
                ? new LoudnessMeasurement(values[0], values[1], values[2], values[3], values[4])
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Target(double targetLufs) =>
        $"I={Format(targetLufs)}:TP={Format(TruePeakDb)}:LRA={Format(LoudnessRangeLu)}";

    private static string Format(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static double Read(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : double.NaN;
}
