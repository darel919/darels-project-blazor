namespace dpOnDotnet.Processing.Packaging;

internal static class VideoValidation
{
    public static async Task<VideoMeasure> MeasureAsync(PackageSession session, VideoRendition video, CancellationToken ct)
    {
        var loaded = await PlaylistFiles.LoadAsync(session.Context.OutputDirectory, video.Name, ct);
        var report = await Probing.PlaylistAsync(session.Options, loaded.FilePath, ct);
        var stream = OutputCheck.SingleStream(report.VideoStreams, "video");
        CheckStream(stream, video);
        var frameRate = stream.FrameRate ?? throw new InvalidDataException("The video frame rate is unknown.");
        var frameSeconds = 1.0 / frameRate.Value;
        OutputCheck.Duration(report.DurationSeconds, session.ProgramDuration, frameSeconds);
        var keyframes = await Probing.KeyframesAsync(session.Options, loaded.FilePath, session.RunTimeout, ct);
        KeyframeAlignment.Verify(keyframes, loaded.Stats.Durations, frameSeconds);
        await SampleDecode.VerifyAsync(session.Options, loaded.FilePath, ct);
        return new VideoMeasure(RenditionNames.Playlist(video.Name), stream.Width, stream.Height, CodecStrings.Video(stream),
            frameRate.Value, CodecStrings.Range(stream.ColorTransfer), stream.StartTime ?? 0, report.DurationSeconds, loaded.Stats);
    }

    private static void CheckStream(ProbedStream stream, VideoRendition video)
    {
        OutputCheck.That(stream.CodecName == video.Codec, "The video codec differs from the plan.");
        OutputCheck.That(stream.Width == video.Width && stream.Height == video.Height, "The video size differs from the plan.");
        OutputCheck.That(!stream.HasRotation, "The output still carries rotation metadata.");
        OutputCheck.That((CodecStrings.Range(stream.ColorTransfer) != "SDR") == video.Hdr,
            "The video dynamic range differs from the plan.");
    }
}
