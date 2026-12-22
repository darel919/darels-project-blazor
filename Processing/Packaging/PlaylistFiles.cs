namespace dpOnDotnet.Processing.Packaging;

internal sealed record LoadedPlaylist(string FilePath, MediaPlaylist Playlist, SegmentStats Stats);

internal static class PlaylistFiles
{
    public static async Task<LoadedPlaylist> LoadAsync(string directory, string name, CancellationToken ct)
    {
        var filePath = Path.Combine(directory, RenditionNames.Playlist(name));
        var info = new FileInfo(filePath);
        OutputCheck.That(info.Exists && info.Length > 0, "A planned playlist was not produced.");
        var playlist = MediaPlaylist.Parse(await File.ReadAllTextAsync(filePath, ct));
        OutputCheck.That(playlist.EndList && playlist.Vod && playlist.Segments.Count > 0,
            "A playlist is not a complete VOD playlist.");
        var bytes = playlist.Segments.Select(segment => SegmentBytes(directory, segment.Uri)).ToList();
        if (playlist.InitUri is { } init)
        {
            SegmentBytes(directory, init);
        }

        var durations = playlist.Segments.Select(segment => segment.Duration).ToList();
        return new LoadedPlaylist(filePath, playlist, new SegmentStats(durations, bytes));
    }

    private static long SegmentBytes(string directory, string uri)
    {
        OutputCheck.That(RenditionNames.IsBareFileName(uri), "A playlist references an invalid path.");
        var info = new FileInfo(Path.Combine(directory, uri));
        OutputCheck.That(info.Exists && info.Length > 0, "A playlist references a missing or empty file.");
        return info.Length;
    }
}
