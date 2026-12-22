using System.Text.Json.Nodes;

namespace dpOnDotnet.Processing;

public static class ProbeParser
{
    private static readonly HashSet<string> TextSubtitleCodecs = ["subrip", "ass", "ssa", "mov_text", "webvtt", "text"];
    private const string Hdr10PlusSideData = "HDR Dynamic Metadata SMPTE2094-40 (HDR10+)";

    public static SourceInfo Parse(string json, long sizeBytes)
    {
        var root = JsonNode.Parse(json) ?? throw new UnsupportedMediaException("ffprobe returned no data.");
        var streams = root["streams"] as JsonArray ?? throw new UnsupportedMediaException("ffprobe reported no streams.");
        var format = root["format"];
        var duration = format.Real("duration");
        if (duration is not > 0)
        {
            throw new UnsupportedMediaException("The media duration could not be determined.");
        }

        var videoStream = streams.FirstOrDefault(IsVideo) ?? throw new UnsupportedMediaException("The file has no video stream.");
        var audio = streams.Where(stream => stream.Text("codec_type") == "audio").Select(ParseAudio).ToList();
        var subtitles = streams.Where(stream => stream.Text("codec_type") == "subtitle").Select(ParseSubtitle).ToList();
        return new SourceInfo(format.Text("format_name") ?? "", duration.Value, sizeBytes, ParseVideo(videoStream), audio, subtitles);
    }

    public static bool HasHdr10PlusMetadata(string frameJson)
    {
        var root = JsonNode.Parse(frameJson);
        return root?["frames"] is JsonArray frames && frames.Any(frame => frame.SideData(Hdr10PlusSideData) is not null);
    }

    private static bool IsVideo(JsonNode? stream) => stream.Text("codec_type") == "video" && !stream.Flag("attached_pic");

    private static VideoStream ParseVideo(JsonNode stream)
    {
        var width = stream.RequiredInt("width");
        var height = stream.RequiredInt("height");
        var (sarNum, sarDen) = stream.Rational("sample_aspect_ratio") ?? (1, 1);
        var rotation = ParseRotation(stream);
        var squareWidth = Math.Max(1, (int)Math.Round(width * (double)sarNum / sarDen));
        var (displayWidth, displayHeight) = rotation is 90 or 270 ? (height, squareWidth) : (squareWidth, height);
        var (frameNum, frameDen, variable) = ParseFrameRate(stream);
        var pixelFormat = stream.Text("pix_fmt") ?? "";
        var transfer = stream.Text("color_transfer");
        var primaries = stream.Text("color_primaries");
        var fieldOrder = stream.Text("field_order");
        return new VideoStream(stream.RequiredInt("index"), stream.Text("codec_name") ?? "", width, height, rotation, sarNum, sarDen,
            displayWidth, displayHeight, frameNum, frameDen, variable, pixelFormat, ParseBitDepth(stream, pixelFormat),
            transfer, primaries, stream.Text("color_space"), stream.Text("color_range"),
            fieldOrder is not (null or "progressive" or "unknown"), ClassifyHdr(stream, transfer, primaries),
            HdrMetadataParser.Parse(stream))
        {
            TimeBase = stream.Text("time_base"),
            DisplayAspectRatio = stream.Text("display_aspect_ratio"),
        };
    }

    private static int ParseRotation(JsonNode stream)
    {
        var matrix = stream.SideData("Display Matrix")?.Real("rotation");
        var clockwise = matrix is { } counterClockwise ? -Math.Round(counterClockwise) : stream["tags"].Integer("rotate") ?? 0;
        var normalized = (int)(((Math.Round(clockwise) % 360) + 360) % 360);
        if (normalized % 90 != 0)
        {
            throw new UnsupportedOrientationException(
                $"The video is rotated {clockwise} degrees, which is not a multiple of 90, so its orientation cannot be determined. Upload a file rotated by 0, 90, 180 or 270 degrees.");
        }

        return normalized;
    }

    private static (int Num, int Den, bool Variable) ParseFrameRate(JsonNode stream)
    {
        var average = stream.Rational("avg_frame_rate");
        var real = stream.Rational("r_frame_rate");
        var rate = average ?? (real ?? throw new UnsupportedMediaException("The video frame rate could not be determined."));
        if (average is null || real is null)
        {
            return (rate.Num, rate.Den, false);
        }

        var ratio = (double)average.Value.Num * real.Value.Den / ((double)average.Value.Den * real.Value.Num);
        return (rate.Num, rate.Den, Math.Abs(ratio - 1) > 0.01);
    }

    private static int ParseBitDepth(JsonNode stream, string pixelFormat)
    {
        var bits = stream.Integer("bits_per_raw_sample");
        if (bits is > 0)
        {
            return bits.Value;
        }

        return pixelFormat.Contains("p12") ? 12 : pixelFormat.Contains("p10") ? 10 : 8;
    }

    private static HdrKind ClassifyHdr(JsonNode stream, string? transfer, string? primaries)
    {
        if (stream.SideData("DOVI configuration record") is not null)
        {
            return HdrKind.DolbyVision;
        }

        return transfer switch
        {
            "smpte2084" => HdrKind.Hdr10,
            "arib-std-b67" => HdrKind.Hlg,
            null or "unknown" when primaries == "bt2020" => HdrKind.Unknown,
            _ => HdrKind.Sdr,
        };
    }

    private static AudioStream ParseAudio(JsonNode? stream) =>
        new(stream.RequiredInt("index"), stream.Text("codec_name") ?? "", stream.Integer("channels") ?? 0,
            stream.Text("channel_layout"), stream.Tag("language"), stream.Tag("title"), stream.Flag("default"));

    private static SubtitleStream ParseSubtitle(JsonNode? stream)
    {
        var codec = stream.Text("codec_name") ?? "";
        return new(stream.RequiredInt("index"), codec, stream.Tag("language"), stream.Tag("title"), stream.Flag("forced"),
            stream.Flag("default"), TextSubtitleCodecs.Contains(codec));
    }
}
