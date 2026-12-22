using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing;

public sealed record VideoCodecSelection(VideoCodecChoice Choice, string CodecName, string Encoder);

public static class VideoPlanning
{
    private const string H264Codec = "h264";
    private const string HevcCodec = "hevc";
    private const string HdrPrefix = "hevc_hdr";

    public static (IReadOnlyList<VideoCodecChoice> Offered, IReadOnlyDictionary<VideoCodecChoice, string> Unavailable) Describe(
        EncodingSettings settings, FfmpegCapabilities capabilities)
    {
        var offered = new List<VideoCodecChoice>();
        var unavailable = new Dictionary<VideoCodecChoice, string>();
        foreach (var choice in Enum.GetValues<VideoCodecChoice>())
        {
            if (Unavailable(choice, settings, capabilities) is { } reason)
            {
                unavailable[choice] = reason;
            }
            else
            {
                offered.Add(choice);
            }
        }

        return (offered, unavailable);
    }

    public static VideoCodecSelection Resolve(VideoCodecChoice requested, EncodingSettings settings, FfmpegCapabilities capabilities,
        List<string> warnings)
    {
        if (Encoder(VideoCodecChoice.Compatible, capabilities) is null)
        {
            throw new PlanException(MissingReason(VideoCodecChoice.Compatible));
        }

        if (Unavailable(requested, settings, capabilities) is not { } reason)
        {
            return Select(requested, capabilities);
        }

        if (requested == VideoCodecChoice.Compatible || settings.EncoderFallback == EncoderFallback.None)
        {
            throw new PlanException(reason);
        }

        warnings.Add($"{Label(requested)} output is unavailable ({reason}), so this video uses compatible H.264 output instead.");
        return Select(VideoCodecChoice.Compatible, capabilities);
    }

    public static IReadOnlyList<VideoRendition> Ladders(IReadOnlyList<OutputSize> selected, VideoCodecSelection codec, bool hdr)
    {
        var videos = new List<VideoRendition>();
        AddLadder(videos, selected, H264Codec, H264Codec, VideoEncoders.H264, hdr: false);
        if (hdr)
        {
            AddLadder(videos, selected, HdrPrefix, HevcCodec, VideoEncoders.Hevc, hdr: true);
        }
        else if (codec.Choice != VideoCodecChoice.Compatible)
        {
            AddLadder(videos, selected, codec.CodecName, codec.CodecName, codec.Encoder, hdr: false);
        }

        return videos;
    }

    private static void AddLadder(List<VideoRendition> videos, IReadOnlyList<OutputSize> selected, string prefix, string codec,
        string encoder, bool hdr)
    {
        foreach (var size in selected)
        {
            videos.Add(new VideoRendition($"{prefix}_{size.PresetName}", size.Width, size.Height, size.Preset, hdr, codec, encoder));
        }
    }

    private static VideoCodecSelection Select(VideoCodecChoice choice, FfmpegCapabilities capabilities) =>
        new(choice, CodecName(choice), Encoder(choice, capabilities) ?? throw new PlanException(MissingReason(choice)));

    private static string? Unavailable(VideoCodecChoice choice, EncodingSettings settings, FfmpegCapabilities capabilities)
    {
        if (choice == VideoCodecChoice.Hevc && !settings.EnableHevc)
        {
            return "HEVC outputs are turned off by the administrator.";
        }

        if (choice == VideoCodecChoice.Av1 && !settings.EnableAv1)
        {
            return "AV1 outputs are turned off by the administrator.";
        }

        return Encoder(choice, capabilities) is null ? MissingReason(choice) : null;
    }

    private static string? Encoder(VideoCodecChoice choice, FfmpegCapabilities capabilities) => choice switch
    {
        VideoCodecChoice.Compatible => capabilities.Encoders.Contains(VideoEncoders.H264) ? VideoEncoders.H264 : null,
        VideoCodecChoice.Hevc => capabilities.Encoders.Contains(VideoEncoders.Hevc) ? VideoEncoders.Hevc : null,
        _ => VideoEncoders.Av1(capabilities),
    };

    private static string MissingReason(VideoCodecChoice choice) => choice switch
    {
        VideoCodecChoice.Compatible => "This FFmpeg build has no libx264 encoder, so H.264 output is unavailable.",
        VideoCodecChoice.Hevc => "This FFmpeg build has no libx265 encoder, so HEVC output is unavailable.",
        _ => "No AV1 encoder (libsvtav1, libaom-av1 or librav1e) is in this FFmpeg build.",
    };

    private static string Label(VideoCodecChoice choice) => choice switch
    {
        VideoCodecChoice.Compatible => "Compatible H.264",
        VideoCodecChoice.Hevc => "HEVC",
        _ => "AV1",
    };

    private static string CodecName(VideoCodecChoice choice) => choice switch
    {
        VideoCodecChoice.Compatible => H264Codec,
        VideoCodecChoice.Hevc => HevcCodec,
        _ => "av1",
    };
}
