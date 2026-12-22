using dpOnDotnet.Processing;

namespace dpOnDotnet.Components.Admin.EncodingConfig;

public sealed record SampleSource(string Label, SourceInfo Source);

public static class SampleSources
{
    private const string Container = "mov,mp4,m4a,3gp,3g2,mj2";
    private const double DurationSeconds = 600;
    private const long SizeBytes = 1_500_000_000;

    public static IReadOnlyList<SampleSource> All { get; } =
    [
        new("1920x1080 SDR, stereo", Build(Sdr(1920, 1080), Stereo())),
        new("1280x720 SDR, stereo", Build(Sdr(1280, 720), Stereo())),
        new("1080x1920 portrait SDR, stereo", Build(Sdr(1080, 1920), Stereo())),
        new("3840x2160 HDR10, 5.1", Build(Hdr10(3840, 2160), Surround())),
    ];

    private static SourceInfo Build(VideoStream video, IReadOnlyList<AudioStream> audio) =>
        new(Container, DurationSeconds, SizeBytes, video, audio, []);

    private static VideoStream Sdr(int width, int height) =>
        new(0, "h264", width, height, 0, 1, 1, width, height, 30, 1, false, "yuv420p", 8,
            "bt709", "bt709", "bt709", "tv", false, HdrKind.Sdr);

    private static VideoStream Hdr10(int width, int height) =>
        new(0, "hevc", width, height, 0, 1, 1, width, height, 24, 1, false, "yuv420p10le", 10,
            "smpte2084", "bt2020", "bt2020nc", "tv", false, HdrKind.Hdr10);

    private static IReadOnlyList<AudioStream> Stereo() =>
        [new AudioStream(1, "aac", 2, "stereo", "eng", null, true)];

    private static IReadOnlyList<AudioStream> Surround() =>
        [new AudioStream(1, "aac", 6, "5.1", "eng", null, true)];
}
