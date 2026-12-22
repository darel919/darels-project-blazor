using System.Globalization;

namespace dpOnDotnet.Data;

public static class SqliteTime
{
    private const string TextFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    public static string Format(DateTimeOffset value) =>
        value.ToUniversalTime().ToString(TextFormat, CultureInfo.InvariantCulture);

    public static DateTimeOffset Parse(string text) =>
        DateTimeOffset.ParseExact(text, TextFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    public static DateTimeOffset? ParseNullable(string? text) =>
        text is null ? null : Parse(text);

    public static string? FormatNullable(DateTimeOffset? value) =>
        value is null ? null : Format(value.Value);
}
