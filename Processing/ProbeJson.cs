using System.Globalization;
using System.Text.Json.Nodes;

namespace dpOnDotnet.Processing;

internal static class ProbeJson
{
    public static string? Text(this JsonNode? node, string key) =>
        node?[key] is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    public static int? Integer(this JsonNode? node, string key)
    {
        if (node?[key] is not JsonValue value)
        {
            return null;
        }

        if (value.TryGetValue(out int number))
        {
            return number;
        }

        if (value.TryGetValue(out string? text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    public static double? Real(this JsonNode? node, string key)
    {
        if (node?[key] is not JsonValue value)
        {
            return null;
        }

        if (value.TryGetValue(out double number))
        {
            return number;
        }

        if (value.TryGetValue(out string? text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    public static (int Num, int Den)? Rational(this JsonNode? node, string key)
    {
        var parts = node.Text(key)?.Split('/');
        if (parts is not [{ } numerator, { } denominator])
        {
            return null;
        }

        if (!int.TryParse(numerator, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num)
            || !int.TryParse(denominator, NumberStyles.Integer, CultureInfo.InvariantCulture, out var den)
            || num <= 0 || den <= 0)
        {
            return null;
        }

        return (num, den);
    }

    public static string? Tag(this JsonNode? node, string key) => node?["tags"].Text(key);

    public static bool Flag(this JsonNode? node, string key) => node?["disposition"].Integer(key) == 1;

    public static JsonNode? SideData(this JsonNode? node, string type) =>
        (node?["side_data_list"] as JsonArray)?.FirstOrDefault(entry => entry.Text("side_data_type") == type);

    public static int RequiredInt(this JsonNode? node, string key) =>
        node.Integer(key) ?? throw new UnsupportedMediaException($"ffprobe output is missing '{key}'.");
}
