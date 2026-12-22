using System.Globalization;

namespace dpOnDotnet.Processing.Packaging;

internal static class Hdr10Signaling
{
    public static string X265Params(HdrMetadata? metadata)
    {
        var parts = new List<string> { "repeat-headers=1" };
        if (metadata?.Mastering is { } display)
        {
            parts.Add(MasterDisplay(display));
        }

        if (metadata?.ContentLight is { } light)
        {
            parts.Add($"max-cll={Format(light.MaxContentLight)},{Format(light.MaxFrameAverageLight)}");
        }

        return string.Join(':', parts);
    }

    private static string MasterDisplay(MasteringDisplay display) =>
        $"master-display=G({Pair(display.GreenX, display.GreenY)})B({Pair(display.BlueX, display.BlueY)})" +
        $"R({Pair(display.RedX, display.RedY)})WP({Pair(display.WhiteX, display.WhiteY)})" +
        $"L({Format(display.MaxLuminance)},{Format(display.MinLuminance)})";

    private static string Pair(int x, int y) => $"{Format(x)},{Format(y)}";

    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);
}
