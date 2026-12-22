using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace dpOnDotnet.Import;

internal sealed record Extras(string? Json, IReadOnlyList<string> Names);

internal static partial class PocketBaseFields
{
    private const string TimeFormat = "yyyy-MM-dd HH:mm:ss.fff'Z'";

    public static JsonObject AsRecord(JsonNode? node) =>
        node as JsonObject ?? throw new RecordRejectedException("Record is not a JSON object.");

    public static string RequiredId(JsonObject record)
    {
        var id = RequiredText(record, "id");
        return IdPattern().IsMatch(id) ? id : throw new RecordRejectedException("Field id must be 1-64 letters, digits, '-' or '_'.");
    }

    public static string RequiredText(JsonObject record, string name)
    {
        var text = OptionalText(record, name, string.Empty);
        return string.IsNullOrWhiteSpace(text) ? throw Reject(name, "is required") : text;
    }

    public static string OptionalText(JsonObject record, string name, string fallback)
    {
        if (!record.TryGetPropertyValue(name, out var node) || node is null)
        {
            return fallback;
        }

        return node is JsonValue value && value.TryGetValue<string>(out var text)
            ? text
            : throw Reject(name, "must be a string");
    }

    public static bool OptionalBool(JsonObject record, string name, bool fallback)
    {
        if (!record.TryGetPropertyValue(name, out var node) || node is null)
        {
            return fallback;
        }

        return node is JsonValue value && value.TryGetValue<bool>(out var flag)
            ? flag
            : throw Reject(name, "must be a boolean");
    }

    public static long OptionalCount(JsonObject record, string name)
    {
        if (!record.TryGetPropertyValue(name, out var node) || node is null)
        {
            return 0;
        }

        return node is JsonValue value && value.TryGetValue<long>(out var count) && count >= 0
            ? count
            : throw Reject(name, "must be a non-negative integer");
    }

    public static DateTimeOffset RequiredTime(JsonObject record, string name)
    {
        var text = RequiredText(record, name);
        return DateTimeOffset.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time)
            ? time
            : throw Reject(name, "is not a yyyy-MM-dd HH:mm:ss.fffZ timestamp");
    }

    public static IReadOnlyList<string> TextList(JsonObject record, string name)
    {
        if (!record.TryGetPropertyValue(name, out var node) || node is null)
        {
            return [];
        }

        if (node is not JsonArray array)
        {
            throw Reject(name, "must be an array");
        }

        var values = new List<string>(array.Count);
        foreach (var item in array)
        {
            if (item is not JsonValue value || !value.TryGetValue<string>(out var text) || string.IsNullOrWhiteSpace(text))
            {
                throw Reject(name, "must contain only non-empty strings");
            }

            values.Add(text);
        }

        return values.Distinct(StringComparer.Ordinal).ToList();
    }

    public static JsonObject Unmapped(JsonObject record, IReadOnlySet<string> knownFields)
    {
        var extra = new JsonObject();
        foreach (var (name, node) in record)
        {
            if (!knownFields.Contains(name))
            {
                extra[name] = node?.DeepClone();
            }
        }

        return extra;
    }

    public static Extras Describe(JsonObject extra) =>
        extra.Count == 0
            ? new Extras(null, [])
            : new Extras(extra.ToJsonString(), extra.Select(field => field.Key).ToList());

    public static RecordRejectedException Reject(string field, string problem) =>
        new($"Field {field} {problem}.");

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex IdPattern();
}
