namespace dpOnDotnet.Processing.Packaging;

internal static class SubtitlePackager
{
    private const long MaxSubtitleBytes = 16L * 1024 * 1024;

    public static async Task<IReadOnlyList<SubtitleMeasure>> FinalizeAsync(PackageSession session, double startSeconds,
        double durationSeconds, CancellationToken ct)
    {
        var measures = new List<SubtitleMeasure>();
        foreach (var subtitle in session.Plan.Subtitles)
        {
            var vttPath = session.Context.OutputPath(RenditionNames.Vtt(subtitle.Name));
            var text = await ReadBoundedAsync(vttPath, ct);
            await File.WriteAllTextAsync(vttPath, WebVttPackaging.WithTimestampMap(text, startSeconds), ct);
            var playlist = WebVttPackaging.Playlist(RenditionNames.Vtt(subtitle.Name), durationSeconds);
            await File.WriteAllTextAsync(session.Context.OutputPath(RenditionNames.Playlist(subtitle.Name)), playlist, ct);
            measures.Add(new SubtitleMeasure(RenditionNames.Playlist(subtitle.Name), subtitle.Language, subtitle.Label,
                subtitle.IsForced, subtitle.IsDefault));
        }

        return measures;
    }

    private static async Task<string> ReadBoundedAsync(string path, CancellationToken ct)
    {
        var info = new FileInfo(path);
        OutputCheck.That(info.Exists && info.Length <= MaxSubtitleBytes, "A subtitle file is missing or too large.");
        return await File.ReadAllTextAsync(path, ct);
    }
}
