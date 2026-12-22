using System.Globalization;

namespace dpOnDotnet.Components.Formatting;

public static class ViewCount
{
    public static string Label(long views) =>
        views > 0
            ? $"{views.ToString("N0", CultureInfo.InvariantCulture)} {(views == 1 ? "view" : "views")}"
            : "No views";
}
