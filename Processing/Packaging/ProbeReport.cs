using System.Text.Json.Nodes;

namespace dpOnDotnet.Processing.Packaging;

internal sealed record ProbedStream(string CodecType, string CodecName, string Profile, int Level, int Width, int Height,
    int Channels, string PixelFormat, Fraction? FrameRate, string ColorTransfer, bool HasRotation, double? StartTime);

internal sealed record ProbeReport(double DurationSeconds, IReadOnlyList<ProbedStream> Streams)
{
    public IReadOnlyList<ProbedStream> VideoStreams => Streams.Where(stream => stream.CodecType == "video").ToList();

    public IReadOnlyList<ProbedStream> AudioStreams => Streams.Where(stream => stream.CodecType == "audio").ToList();

    public static ProbeReport Parse(string json)
    {
        var root = JsonNode.Parse(json) ?? throw new UnsupportedMediaException("ffprobe returned no data.");
        var duration = root["format"].Real("duration") ?? 0;
        var streams = (root["streams"] as JsonArray)?.Select(ParseStream).ToList() ?? new List<ProbedStream>();
        return new ProbeReport(duration, streams);
    }

    private static ProbedStream ParseStream(JsonNode? stream) => new(
        stream.Text("codec_type") ?? "",
        stream.Text("codec_name") ?? "",
        stream.Text("profile") ?? "",
        stream.Integer("level") ?? 0,
        stream.Integer("width") ?? 0,
        stream.Integer("height") ?? 0,
        stream.Integer("channels") ?? 0,
        stream.Text("pix_fmt") ?? "",
        FrameRate(stream),
        stream.Text("color_transfer") ?? "",
        HasRotation(stream),
        stream.Real("start_time"));

    private static Fraction? FrameRate(JsonNode? stream)
    {
        var rate = stream.Rational("r_frame_rate");
        return rate is { } value ? new Fraction(value.Num, value.Den) : null;
    }

    private static bool HasRotation(JsonNode? stream) =>
        stream.SideData("Display Matrix") is not null || stream.Tag("rotate") is not null;
}
