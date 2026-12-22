using System.Text.Json.Nodes;

namespace dpOnDotnet.Processing;

public static class HdrMetadataParser
{
    private const string MasteringType = "Mastering display metadata";
    private const string ContentLightType = "Content light level metadata";
    private const int ChromaticityScale = 50000;
    private const int LuminanceScale = 10000;
    private static readonly string[] ChromaticityKeys =
        ["green_x", "green_y", "blue_x", "blue_y", "red_x", "red_y", "white_point_x", "white_point_y"];

    public static HdrMetadata? Parse(JsonNode? stream)
    {
        var mastering = Mastering(stream.SideData(MasteringType));
        var light = LightLevel(stream.SideData(ContentLightType));
        return mastering is null && light is null ? null : new HdrMetadata(mastering, light);
    }

    private static MasteringDisplay? Mastering(JsonNode? data)
    {
        if (data is null)
        {
            return null;
        }

        var chromaticity = Scaled(data, ChromaticityKeys, ChromaticityScale);
        var max = Scaled(data, ["max_luminance"], LuminanceScale);
        var min = Scaled(data, ["min_luminance"], LuminanceScale);
        if (chromaticity is null || max is null || min is null)
        {
            return null;
        }

        return new MasteringDisplay(chromaticity[0], chromaticity[1], chromaticity[2], chromaticity[3], chromaticity[4],
            chromaticity[5], chromaticity[6], chromaticity[7], max[0], min[0]);
    }

    private static ContentLight? LightLevel(JsonNode? data)
    {
        if (data is null)
        {
            return null;
        }

        var maxContent = data.Integer("max_content") ?? 0;
        var maxAverage = data.Integer("max_average") ?? 0;
        return maxContent == 0 && maxAverage == 0 ? null : new ContentLight(maxContent, maxAverage);
    }

    private static int[]? Scaled(JsonNode data, string[] keys, int scale)
    {
        var values = new int[keys.Length];
        for (var index = 0; index < keys.Length; index++)
        {
            if (data.Rational(keys[index]) is not { } rational)
            {
                return null;
            }

            values[index] = (int)Math.Round((double)rational.Num * scale / rational.Den);
        }

        return values;
    }
}
