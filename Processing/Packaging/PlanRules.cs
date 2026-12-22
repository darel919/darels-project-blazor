namespace dpOnDotnet.Processing.Packaging;

internal static class PlanRules
{
    private static readonly HashSet<string> VideoCodecs = new(StringComparer.Ordinal) { "h264", "hevc", "av1" };
    private static readonly HashSet<string> AudioCodecs = new(StringComparer.Ordinal) { "aac", "ac3", "copy" };
    private static readonly HashSet<string> PackagedCopyCodecs = new(StringComparer.Ordinal) { "aac", "ac3", "eac3" };
    private static readonly HashSet<int> ChannelCounts = new() { 1, 2, 6, 8 };

    public static void Validate(PackageRequest request)
    {
        var plan = request.Plan;
        var source = request.Source;
        OutputCheck.That(source.DurationSeconds > 0, "The source duration is unknown.");
        OutputCheck.That(plan.Videos.Count > 0, "At least one video rendition is required.");
        OutputCheck.That(plan.FrameRateNum > 0 && plan.FrameRateDen > 0, "The frame rate is invalid.");
        OutputCheck.That(plan.SegmentSeconds > 0, "The segment length is invalid.");
        var names = new HashSet<string>(StringComparer.Ordinal) { RenditionNames.Master };
        foreach (var video in plan.Videos)
        {
            ValidateVideo(video, source, plan);
            Register(names, video.Name);
        }

        foreach (var audio in plan.Audios)
        {
            ValidateAudio(audio, source);
            Register(names, audio.Name);
        }

        foreach (var subtitle in plan.Subtitles)
        {
            ValidateSubtitle(subtitle, source);
            Register(names, subtitle.Name);
        }
    }

    private static void Register(HashSet<string> names, string name)
    {
        RenditionNames.Validate(name);
        OutputCheck.That(names.Add(name), "Rendition names must be unique.");
    }

    private static void ValidateVideo(VideoRendition video, SourceInfo source, EncodePlan plan)
    {
        var stream = source.Video;
        OutputCheck.That(VideoCodecs.Contains(video.Codec), "A planned video codec is not supported.");
        OutputCheck.That(video.Width > 0 && video.Height > 0 && video.Width % 2 == 0 && video.Height % 2 == 0,
            "Rendition dimensions must be positive even numbers.");
        OutputCheck.That(video.Width <= stream.DisplayWidth && video.Height <= stream.DisplayHeight,
            "A rendition would upscale the source.");
        if (video.Hdr)
        {
            OutputCheck.That(video.Codec == "hevc", "HDR output requires HEVC.");
            OutputCheck.That(stream.HasHdrSignal, "HDR output requires a verified HDR10 or HLG source.");
        }
        else
        {
            OutputCheck.That(!IsHdr(stream.Hdr) || plan.ToneMap, "HDR sources need tone mapping for SDR renditions.");
        }
    }

    private static void ValidateAudio(AudioRendition audio, SourceInfo source)
    {
        OutputCheck.That(AudioCodecs.Contains(audio.Codec), "A planned audio codec is not supported.");
        var stream = source.Audio.FirstOrDefault(track => track.Index == audio.SourceIndex)
            ?? throw new InvalidDataException("A planned audio track is not in the source.");
        OutputCheck.That(ChannelCounts.Contains(audio.Channels) && audio.Channels <= stream.Channels,
            "A planned audio channel count is not valid.");
        if (audio.Codec == "copy")
        {
            OutputCheck.That(PackagedCopyCodecs.Contains(stream.Codec) && audio.Channels == stream.Channels,
                "The original audio cannot be packaged unchanged.");
        }
    }

    private static void ValidateSubtitle(SubtitleRendition subtitle, SourceInfo source)
    {
        var stream = source.Subtitles.FirstOrDefault(track => track.Index == subtitle.SourceIndex)
            ?? throw new InvalidDataException("A planned subtitle track is not in the source.");
        if (!stream.IsText)
        {
            throw new UnsupportedMediaException("Bitmap subtitles cannot be packaged as WebVTT and the original is retained.");
        }
    }

    private static bool IsHdr(HdrKind kind) => kind is HdrKind.Hdr10 or HdrKind.Hlg or HdrKind.DolbyVision;
}
