namespace dpOnDotnet.Processing.Packaging;

internal sealed record OutroInfo(string Path, double DurationSeconds, bool HasAudio, bool IsPortrait);

internal sealed record EncodeContext(string SourcePath, SourceInfo Source, OutroInfo? Outro, EncodePlan Plan, int Threads,
    string OutputDirectory)
{
    public AudioStream AudioAt(int index) =>
        Source.Audio.FirstOrDefault(stream => stream.Index == index)
        ?? throw new InvalidDataException("A planned audio track is not in the source.");

    public SubtitleStream SubtitleAt(int index) =>
        Source.Subtitles.FirstOrDefault(stream => stream.Index == index)
        ?? throw new InvalidDataException("A planned subtitle track is not in the source.");

    public string OutputPath(string fileName) => Path.Combine(OutputDirectory, fileName);
}
