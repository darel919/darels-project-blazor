using dpOnDotnet.Processing;
using dpOnDotnet.Processing.Packaging;
using dpOnDotnet.Settings;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class EncodeFixtureTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "dp-fixture-" + Guid.NewGuid().ToString("N"));
    private readonly ProcessingOptions options = new();
    private readonly EncodePlanner planner = new();

    public EncodeFixtureTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task H264_aac_source_is_reencoded_to_h264_and_packages()
    {
        FfmpegFixtures.RequireOnPath();
        var source = await FfmpegFixtures.CreateAsync(Path.Combine(root, "h264.mp4"), Ct,
            "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=25:duration=2",
            "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000:duration=2",
            "-map", "0:v:0", "-map", "1:a:0", "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", "-c:a", "aac");

        var run = await PackageAsync("h264", source, Choices("360p"));

        var video = Assert.Single(run.Plan.Videos);
        Assert.Equal("h264", video.Codec);
        Assert.Equal(VideoEncoders.H264, video.Encoder);
        Assert.Equal("h264", run.Info.Video.Codec);
        Assert.Equal("aac", Assert.Single(run.Info.Audio).Codec);
        Assert.Contains("avc1.", run.Master, StringComparison.Ordinal);
        Assert.Contains("mp4a.40.2", run.Master, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Surround_51_audio_keeps_six_channels_and_adds_a_stereo_rendition()
    {
        FfmpegFixtures.RequireOnPath();
        var source = await FfmpegFixtures.CreateAsync(Path.Combine(root, "surround.mp4"), Ct,
            "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=25:duration=2",
            "-f", "lavfi", "-i", "anullsrc=channel_layout=5.1:sample_rate=48000:duration=2",
            "-map", "0:v:0", "-map", "1:a:0", "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-b:a", "384k");

        var run = await PackageAsync("surround", source, Choices("360p"));

        Assert.Collection(run.Plan.Audios,
            surround =>
            {
                Assert.Equal("aac", surround.Codec);
                Assert.Equal(6, surround.Channels);
                Assert.StartsWith("surround_aac_", surround.Name, StringComparison.Ordinal);
            },
            stereo =>
            {
                Assert.Equal("aac", stereo.Codec);
                Assert.Equal(2, stereo.Channels);
                Assert.StartsWith("stereo_aac_", stereo.Name, StringComparison.Ordinal);
            });
        var surroundSegment = await FirstSegmentAsync(run.Output, run.Plan.Audios[0].Name);
        var stereoSegment = await FirstSegmentAsync(run.Output, run.Plan.Audios[1].Name);
        Assert.Equal(6, await FfmpegFixtures.AudioChannelsAsync(surroundSegment, Ct));
        Assert.Equal(2, await FfmpegFixtures.AudioChannelsAsync(stereoSegment, Ct));
    }

    [Fact]
    public async Task Interlaced_source_is_detected_deinterlaced_and_packages()
    {
        FfmpegFixtures.RequireOnPath();
        var source = await FfmpegFixtures.CreateAsync(Path.Combine(root, "interlaced.mp4"), Ct,
            "-f", "lavfi", "-i", "testsrc2=size=640x480:rate=30:duration=2",
            "-vf", "tinterlace=mode=interleave_top", "-flags", "+ildct+ilme", "-field_order", "tt",
            "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p");

        var run = await PackageAsync("interlaced", source, Choices("480p"));

        Assert.True(run.Info.Video.IsInterlaced);
        Assert.True(run.Plan.Deinterlace);
        Assert.Contains("Interlaced video will be deinterlaced.", run.Plan.Warnings);
        var segment = await FirstSegmentAsync(run.Output, run.Plan.Videos[0].Name);
        Assert.Equal("progressive", await FfmpegFixtures.FieldOrderAsync(segment, Ct));
    }

    [Fact]
    public async Task Hdr10_pq_source_is_detected_as_hdr10()
    {
        FfmpegFixtures.RequireOnPath();
        var source = await CreateHdr10Async();

        var info = await new FfprobeMediaProbe(options).ProbeAsync(source, Ct);

        Assert.Equal(HdrKind.Hdr10, info.Video.Hdr);
        Assert.Equal("hevc", info.Video.Codec);
        Assert.Equal(10, info.Video.BitDepth);
        Assert.Equal("smpte2084", info.Video.ColorTransfer);
        Assert.Equal("bt2020", info.Video.ColorPrimaries);
    }

    [Fact]
    public async Task Hdr10_pq_source_packages_an_hdr10_rendition_when_zscale_exists()
    {
        FfmpegFixtures.RequireOnPath();
        var capabilities = await new CapabilityDetector(options).GetAsync(Ct);
        Assert.SkipWhen(!capabilities.Filters.Contains("zscale"), "This FFmpeg build has no zscale filter.");
        var source = await CreateHdr10Async();

        var run = await PackageAsync("hdr10", source, Choices("360p") with { Hdr = true });

        Assert.Contains(run.Plan.Videos, video => video.Hdr && video.Codec == "hevc");
        Assert.Contains("VIDEO-RANGE=PQ", run.Master, StringComparison.Ordinal);
        Assert.Contains("hvc1.", run.Master, StringComparison.Ordinal);
    }

    private static EncodeChoices Choices(string preset) => new()
    {
        PresetNames = [preset],
        IncludeOutro = false,
    };

    private Task<string> CreateHdr10Async() => FfmpegFixtures.CreateAsync(Path.Combine(root, "hdr10.mp4"), Ct,
        "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=25:duration=2",
        "-vf", "format=yuv420p10le", "-c:v", "libx265", "-preset", "ultrafast",
        "-x265-params", "colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc",
        "-color_primaries", "bt2020", "-color_trc", "smpte2084", "-colorspace", "bt2020nc", "-pix_fmt", "yuv420p10le");

    private async Task<PackagedRun> PackageAsync(string name, string sourcePath, EncodeChoices choices)
    {
        var capabilities = await new CapabilityDetector(options).GetAsync(Ct);
        var info = await new FfprobeMediaProbe(options).ProbeAsync(sourcePath, Ct);
        var settings = new EncodingSettings();
        var plan = planner.Plan(info, choices, settings, capabilities);
        var before = await FfmpegFixtures.Sha256Async(sourcePath, Ct);
        var output = Path.Combine(root, name + "-hls");
        Directory.CreateDirectory(output);

        var result = await new HlsPackager(options).PackageAsync(
            new PackageRequest(sourcePath, info, plan, output, null, 10, 0), (_, _) => { }, Ct);

        Assert.Equal(before, await FfmpegFixtures.Sha256Async(sourcePath, Ct));
        Assert.True(result.DurationSeconds > 0);
        var master = await File.ReadAllTextAsync(Path.Combine(output, "master.m3u8"), Ct);
        Assert.StartsWith("#EXTM3U", master, StringComparison.Ordinal);
        return new PackagedRun(info, plan, output, master);
    }

    private static async Task<string> FirstSegmentAsync(string output, string rendition)
    {
        var playlist = MediaPlaylist.Parse(await File.ReadAllTextAsync(Path.Combine(output, rendition + ".m3u8")));
        return Path.Combine(output, playlist.Segments[0].Uri);
    }

    private sealed record PackagedRun(SourceInfo Info, EncodePlan Plan, string Output, string Master);
}
