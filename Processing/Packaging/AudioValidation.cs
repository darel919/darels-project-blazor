namespace dpOnDotnet.Processing.Packaging;

internal static class AudioValidation
{
    public static async Task<AudioMeasure> MeasureAsync(PackageSession session, AudioRendition audio, CancellationToken ct)
    {
        var loaded = await PlaylistFiles.LoadAsync(session.Context.OutputDirectory, audio.Name, ct);
        var report = await Probing.PlaylistAsync(session.Options, loaded.FilePath, ct);
        var stream = OutputCheck.SingleStream(report.AudioStreams, "audio");
        var expectedCodec = audio.Codec == "copy" ? session.Context.AudioAt(audio.SourceIndex).Codec : audio.Codec;
        OutputCheck.That(stream.CodecName == expectedCodec, "The audio codec differs from the plan.");
        OutputCheck.That(stream.Channels == audio.Channels, "The audio channel count differs from the plan.");
        OutputCheck.Duration(report.DurationSeconds, session.ProgramDuration, 0);
        return new AudioMeasure(RenditionNames.Playlist(audio.Name), audio.GroupId, audio.Language, audio.Label, audio.IsDefault,
            stream.Channels, CodecStrings.Audio(stream.CodecName), loaded.Stats);
    }
}
