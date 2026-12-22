using System.Globalization;

namespace dpOnDotnet.Components.Admin.Shared;

public static class AdminFormat
{
    public const long BytesPerGigabyte = 1L << 30;

    private static readonly string[] SizeUnits = ["B", "KB", "MB", "GB", "TB"];

    public static string Bytes(long bytes)
    {
        var value = (double)bytes;
        var unit = 0;
        while (Math.Abs(value) >= 1024 && unit < SizeUnits.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? $"{bytes} B"
            : $"{value.ToString("0.0", CultureInfo.InvariantCulture)} {SizeUnits[unit]}";
    }

    public static string Duration(TimeSpan span)
    {
        var clamped = span < TimeSpan.Zero ? TimeSpan.Zero : span;
        return clamped.TotalHours >= 1
            ? $"{(int)clamped.TotalHours}h {clamped.Minutes:00}m"
            : clamped.TotalMinutes >= 1
                ? $"{(int)clamped.TotalMinutes}m {clamped.Seconds:00}s"
                : $"{clamped.Seconds}s";
    }

    public static string Time(DateTimeOffset value) =>
        value.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture);

    public static double ToGigabytes(long bytes) => bytes / (double)BytesPerGigabyte;
}
