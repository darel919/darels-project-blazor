namespace dpOnDotnet.Processing.Packaging;

internal static class RenditionEncoder
{
    public static async Task EncodeVideosAsync(PackageSession session, CancellationToken ct)
    {
        foreach (var video in session.Plan.Videos)
        {
            await session.EncodeAsync(VideoCommand.Build(session.Context, video), $"Encoding {Math.Min(video.Width, video.Height)}p video", ct);
        }
    }

    public static async Task EncodeAudiosAsync(PackageSession session, CancellationToken ct)
    {
        foreach (var audio in session.Plan.Audios)
        {
            var loudness = await MeasureLoudnessAsync(session, audio, ct);
            await session.EncodeAsync(AudioCommand.Build(session.Context, audio, loudness), $"Encoding {audio.Label} audio", ct);
        }
    }

    public static async Task ExtractSubtitlesAsync(PackageSession session, CancellationToken ct)
    {
        foreach (var subtitle in session.Plan.Subtitles)
        {
            await session.EncodeAsync(SubtitleCommand.Build(session.Context, subtitle), $"Extracting {subtitle.Name} subtitles", ct);
        }
    }

    private static async Task<string?> MeasureLoudnessAsync(PackageSession session, AudioRendition audio, CancellationToken ct)
    {
        if (!session.Plan.LoudnessNormalization || audio.Codec == "copy")
        {
            return null;
        }

        var target = session.Plan.LoudnessTargetLufs;
        var measureArgs = AudioCommand.Measure(session.Context, audio, LoudnessMeasurement.MeasureFilter(target));
        var result = await session.RunAsync(measureArgs, ct);
        if (result.ExitCode != 0)
        {
            throw new UnsupportedMediaException($"Loudness measurement failed for {audio.Name} audio.");
        }

        var measured = LoudnessMeasurement.Parse(result.ErrorTail);
        if (measured is null)
        {
            session.Warn($"Loudness for {audio.Name} audio could not be measured, so normalization was skipped.");
            return null;
        }

        return measured.Filter(target);
    }
}
