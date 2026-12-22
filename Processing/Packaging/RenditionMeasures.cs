namespace dpOnDotnet.Processing.Packaging;

internal sealed record SegmentStats(IReadOnlyList<double> Durations, IReadOnlyList<long> Bytes);

internal sealed record VideoMeasure(string Uri, int Width, int Height, string CodecString, double FrameRate, string VideoRange,
    double StartSeconds, double DurationSeconds, SegmentStats Stats);

internal sealed record AudioMeasure(string Uri, string GroupId, string Language, string Label, bool IsDefault, int Channels,
    string CodecString, SegmentStats Stats);

internal sealed record SubtitleMeasure(string Uri, string Language, string Label, bool IsForced, bool IsDefault);
