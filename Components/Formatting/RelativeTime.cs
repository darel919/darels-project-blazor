namespace dpOnDotnet.Components.Formatting;

public static class RelativeTime
{
    public static string Format(DateTimeOffset value, DateTimeOffset now)
    {
        var span = now - value;
        if (span.TotalMinutes < 1)
        {
            return "just now";
        }

        if (span.TotalHours < 1)
        {
            return Ago((int)span.TotalMinutes, "minute");
        }

        if (span.TotalDays < 1)
        {
            return Ago((int)span.TotalHours, "hour");
        }

        if (span.TotalDays < 30)
        {
            return Ago((int)span.TotalDays, "day");
        }

        if (span.TotalDays < 365)
        {
            return Ago((int)(span.TotalDays / 30), "month");
        }

        return Ago((int)(span.TotalDays / 365), "year");
    }

    private static string Ago(int count, string unit) =>
        $"{count} {unit}{(count == 1 ? "" : "s")} ago";
}
