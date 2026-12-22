using System.Globalization;
using System.Text.RegularExpressions;

namespace dpOnDotnet.Processing.Packaging;

internal static class VideoEncodeArgs
{
    private const string Av1Quality = "32";
    private const string H264Quality = "21";
    private const string HevcQuality = "23";
    private const string ClosedGop = "open-gop=0:scenecut=0";
    private static readonly Regex TagPattern = new(@"^[a-z0-9-]{1,32}\z", RegexOptions.CultureInvariant);
    private static readonly string[] Bt709Tags =
        ["-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-color_range", "tv"];

    public static List<string> For(VideoRendition video, EncodeContext context)
    {
        var plan = context.Plan;
        var args = new List<string>
        {
            "-c:v", video.Encoder,
            "-pix_fmt", VideoFilters.PixelFormat(video),
            "-r", $"{plan.FrameRateNum}/{plan.FrameRateDen}",
            "-g", GroupOfPictures(plan).ToString(CultureInfo.InvariantCulture),
            "-sc_threshold", "0",
            "-force_key_frames", $"expr:gte(t,n_forced*{plan.SegmentSeconds})",
        };
        args.AddRange(QualityArgs(video));
        args.AddRange(RateCapArgs(video));
        args.AddRange(EncoderArgs(video));
        args.AddRange(ColorArgs(video, context.Source.Video, plan));
        return args;
    }

    private static string[] QualityArgs(VideoRendition video) => video.Encoder switch
    {
        VideoEncoders.H264 => ["-crf", H264Quality],
        VideoEncoders.Hevc => ["-crf", HevcQuality],
        VideoEncoders.SvtAv1 => ["-crf", Av1Quality],
        "libaom-av1" => ["-crf", Av1Quality, "-b:v", $"{video.Preset.VideoBitrateKbps}k"],
        _ => ["-b:v", $"{video.Preset.VideoBitrateKbps}k"],
    };

    private static string[] RateCapArgs(VideoRendition video) =>
        video.Encoder == VideoEncoders.SvtAv1
            ? ["-maxrate", $"{video.Preset.MaxRateKbps}k"]
            : ["-maxrate", $"{video.Preset.MaxRateKbps}k", "-bufsize", $"{video.Preset.BufSizeKbps}k"];

    private static string[] EncoderArgs(VideoRendition video) => video.Encoder switch
    {
        VideoEncoders.H264 => new[] { "-preset", "medium", "-profile:v", "high", "-forced-idr", "1" },
        VideoEncoders.Hevc => new[] { "-preset", "medium", "-profile:v", video.Hdr ? "main10" : "main", "-tag:v", "hvc1", "-forced-idr", "1" },
        VideoEncoders.SvtAv1 => new[] { "-preset", "8" },
        "libaom-av1" => new[] { "-cpu-used", "6", "-row-mt", "1" },
        "librav1e" => new[] { "-speed", "8" },
        _ => throw new InvalidDataException("The planned video encoder is not supported."),
    };

    private static List<string> ColorArgs(VideoRendition video, VideoStream source, EncodePlan plan)
    {
        var args = new List<string>();
        if (!video.Hdr)
        {
            if (plan.ToneMap)
            {
                args.AddRange(Bt709Tags);
            }

            args.AddRange(HevcParams(video, null));
            return args;
        }

        AddTag(args, "-color_primaries", source.ColorPrimaries);
        AddTag(args, "-color_trc", source.ColorTransfer);
        AddTag(args, "-colorspace", source.ColorSpace);
        args.AddRange(HevcParams(video, Hdr10Signaling.X265Params(source.Metadata)));
        return args;
    }

    private static string[] HevcParams(VideoRendition video, string? hdrParams) =>
        video.Encoder != VideoEncoders.Hevc
            ? []
            : ["-x265-params", hdrParams is null ? ClosedGop : $"{ClosedGop}:{hdrParams}"];

    private static int GroupOfPictures(EncodePlan plan) =>
        (int)Math.Ceiling(plan.SegmentSeconds * plan.FrameRateNum / (double)plan.FrameRateDen);

    private static void AddTag(List<string> args, string option, string? value)
    {
        if (value is not null && TagPattern.IsMatch(value))
        {
            args.Add(option);
            args.Add(value);
        }
    }
}
