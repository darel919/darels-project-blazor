using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing;

public sealed class EncodePlanner : IEncodePlanner
{
    public AvailableOptions Describe(SourceInfo source, EncodingSettings settings, FfmpegCapabilities capabilities)
    {
        var sizes = PlanSizing.Available(source, settings);
        var hdr = DescribeHdr(source, settings, capabilities);
        var audio = AudioPlanning.Describe(source, settings, capabilities);
        var audios = AudioPlanning.Renditions(source, AudioMode.Aac, [], settings);
        var bytes = PlanSizing.EstimateBytes(sizes.Where(size => size.Selected), audios, source.DurationSeconds);
        var (codecs, unavailableCodecs) = VideoPlanning.Describe(settings, capabilities);
        return new AvailableOptions(sizes, hdr.Available, hdr.Reason, audio.Modes, audio.Unavailable, audio.IsSurround51,
            SourceWarnings(source), bytes, codecs, unavailableCodecs);
    }

    public EncodePlan Plan(SourceInfo source, EncodeChoices choices, EncodingSettings settings, FfmpegCapabilities capabilities)
    {
        var video = source.Video;
        EnsureVerifiedClassification(video);
        var warnings = SourceWarnings(source);
        if (video.HasHdr10PlusMetadata)
        {
            warnings.Add("HDR10+ dynamic metadata (SMPTE 2094-40) is not kept after re-encoding. Only the HDR10 base layer is retained, so the scene-by-scene tone mapping of the original is lost.");
        }

        var codec = VideoPlanning.Resolve(choices.VideoCodec, settings, capabilities, warnings);
        var toneMap = video.Hdr != HdrKind.Sdr;
        if (toneMap && !capabilities.CanToneMap)
        {
            throw new PlanException("HDR sources need the zscale and tonemap filters for their SDR output, which this FFmpeg build lacks.");
        }

        var hdr = DescribeHdr(source, settings, capabilities);
        if (choices.Hdr && !hdr.Available)
        {
            throw new PlanException(hdr.Reason ?? "HDR output is not available for this source.");
        }

        if (choices.Hdr && codec.Choice == VideoCodecChoice.Av1)
        {
            throw new PlanException("HDR output needs the Compatible or HEVC video option; AV1 output is SDR only.");
        }

        var selected = ResolveSizes(PlanSizing.Available(source, settings), choices.PresetNames);
        AudioPlanning.Validate(source, choices.AudioMode, settings, capabilities);
        var audios = AudioPlanning.Renditions(source, choices.AudioMode, choices.AudioStreamIndexes, settings);
        return new EncodePlan(
            VideoPlanning.Ladders(selected, codec, choices.Hdr), audios, Subtitles(source, choices.SubtitleStreamIndexes),
            toneMap, video.IsInterlaced, video.Rotation, video.FrameRateNum, video.FrameRateDen,
            settings.SegmentSeconds, OutroAllowed(choices.IncludeOutro, audios, warnings), settings.LoudnessNormalization,
            settings.LoudnessTargetLufs, warnings);
    }

    private static bool OutroAllowed(bool requested, IReadOnlyList<AudioRendition> audios, List<string> warnings)
    {
        if (!requested || audios.All(audio => audio.Codec != "copy"))
        {
            return requested;
        }

        warnings.Add("Original audio cannot be combined with an outro, so this video is packaged without one.");
        return false;
    }

    private static (bool Available, string? Reason) DescribeHdr(SourceInfo source, EncodingSettings settings, FfmpegCapabilities capabilities)
    {
        var video = source.Video;
        if (video.Hdr == HdrKind.Sdr)
        {
            return (false, null);
        }

        if (video.Hdr == HdrKind.Unknown)
        {
            return (false, "HDR could not be verified for this source.");
        }

        if (video.Hdr == HdrKind.DolbyVision && !video.HasHdrSignal)
        {
            return (false, "Dolby Vision without an HDR10 or HLG base layer cannot be converted.");
        }

        if (!settings.EnableHdr)
        {
            return (false, "HDR output is disabled by the administrator.");
        }

        if (!capabilities.CanEncodeHdr)
        {
            return (false, "This FFmpeg build has no libx265 encoder for HDR output.");
        }

        return (true, null);
    }

    private static void EnsureVerifiedClassification(VideoStream video)
    {
        if (video.Hdr == HdrKind.Unknown)
        {
            throw new PlanException("HDR classification could not be verified; analyze the source again before choosing outputs.");
        }

        if (video.Hdr == HdrKind.DolbyVision && !video.HasHdrSignal)
        {
            throw new PlanException("Dolby Vision without an HDR10 or HLG base layer cannot be converted.");
        }
    }

    private static IReadOnlyList<OutputSize> ResolveSizes(IReadOnlyList<OutputSize> available, IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            throw new PlanException("Select at least one output resolution.");
        }

        return names.Distinct()
            .Select(name => available.FirstOrDefault(size => size.PresetName == name)
                ?? throw new PlanException($"Output {name} is not available for this source."))
            .OrderBy(size => size.Preset.ShortEdge)
            .ToList();
    }

    private static IReadOnlyList<SubtitleRendition> Subtitles(SourceInfo source, IReadOnlyList<int> requested)
    {
        var renditions = new List<SubtitleRendition>();
        foreach (var index in requested.Distinct())
        {
            var subtitle = source.Subtitles.FirstOrDefault(track => track.Index == index)
                ?? throw new PlanException($"Subtitle track {index} does not exist in the source.");
            if (subtitle.IsText)
            {
                var label = subtitle.Title ?? subtitle.Language ?? $"Subtitle {index}";
                renditions.Add(new SubtitleRendition($"sub_{index}", index, subtitle.Language ?? "und", label, subtitle.IsForced, subtitle.IsDefault));
            }
        }

        return renditions;
    }

    private static List<string> SourceWarnings(SourceInfo source)
    {
        var video = source.Video;
        var warnings = new List<string>();
        if (video.Hdr == HdrKind.Unknown)
        {
            warnings.Add("HDR classification is unverified; outputs cannot be converted until the source is analyzed again.");
        }

        if (video.Hdr == HdrKind.DolbyVision)
        {
            warnings.Add("Dolby Vision dynamic metadata is not kept after re-encoding. Only the HDR10 or HLG base layer is used.");
        }

        if (video.IsVariableFrameRate)
        {
            warnings.Add($"Variable frame rate: the average rate {video.FrameRateNum}/{video.FrameRateDen} fps is encoded as constant frame rate.");
        }

        if (video.IsInterlaced)
        {
            warnings.Add("Interlaced video will be deinterlaced.");
        }

        warnings.AddRange(source.Subtitles.Where(track => !track.IsText)
            .Select(track => $"Bitmap subtitle {track.Index} ({track.Codec}) cannot be packaged and will be skipped."));
        return warnings;
    }
}
