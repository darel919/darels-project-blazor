namespace dpOnDotnet.Processing.Packaging;

internal static class PackageValidator
{
    private const double ReorderDelayFrames = 3;

    public static async Task<PackageResult> ValidateAsync(PackageSession session, CancellationToken ct)
    {
        session.Progress.Publish("Validating", 0);
        var videos = new List<VideoMeasure>();
        foreach (var video in session.Plan.Videos)
        {
            videos.Add(await VideoValidation.MeasureAsync(session, video, ct));
        }

        var reference = videos[0];
        var startTolerance = ReorderDelayFrames / reference.FrameRate;
        OutputCheck.That(videos.All(video => Math.Abs(video.StartSeconds - reference.StartSeconds) <= startTolerance),
            "Video renditions start at different times.");
        var subtitles = await SubtitlePackager.FinalizeAsync(session, reference.StartSeconds, reference.DurationSeconds, ct);
        var audios = new List<AudioMeasure>();
        foreach (var audio in session.Plan.Audios)
        {
            audios.Add(await AudioValidation.MeasureAsync(session, audio, ct));
        }

        CheckAudioGroups(audios, videos);
        var master = MasterPlaylist.Render(videos, audios, subtitles);
        await File.WriteAllTextAsync(session.Context.OutputPath(RenditionNames.Master), master, ct);
        var primary = videos.OrderBy(video => video.VideoRange != "SDR").ThenByDescending(video => video.Width * video.Height).First();
        return new PackageResult(reference.DurationSeconds, primary.Width, primary.Height, session.Warnings);
    }

    private static void CheckAudioGroups(IReadOnlyList<AudioMeasure> audios, IReadOnlyList<VideoMeasure> videos)
    {
        foreach (var group in audios.GroupBy(audio => audio.GroupId, StringComparer.Ordinal))
        {
            OutputCheck.That(group.Count(audio => audio.IsDefault) <= 1, "An audio group has more than one default rendition.");
            foreach (var audio in group)
            {
                OutputCheck.That(videos.All(video => Math.Abs(video.Stats.Durations.Count - audio.Stats.Durations.Count) <= 1),
                    "Audio and video segment counts differ.");
            }
        }
    }
}
