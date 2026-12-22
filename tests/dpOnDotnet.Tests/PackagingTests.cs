using System;
using System.Collections.Generic;
using System.IO;
using dpOnDotnet.Processing;
using dpOnDotnet.Processing.Packaging;
using dpOnDotnet.Settings;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class PackagingTests
{
    private static readonly QualityPreset Preset = new("1080p", 1080, 3000, 3000, 6000, 160, true);

    [Fact]
    public void PortraitVideoCommandMapsAbsoluteStreamAndKeepsPlannedSize()
    {
        var video = new VideoRendition("1080p", 1080, 1920, Preset, false, "h264", "libx264");
        var context = new EncodeContext("/in/source.mp4", PortraitSource(), null, PlanWith([video]), 0, "/out");

        var args = VideoCommand.Build(context, video);

        Assert.Equal("0:0", args[Array.IndexOf(args, "-map") + 1]);
        Assert.Contains(args, arg => arg.StartsWith("scale=1080:1920:flags=lanczos", StringComparison.Ordinal));
        Assert.Equal("144", args[Array.IndexOf(args, "-g") + 1]);
        Assert.Equal("expr:gte(t,n_forced*6)", args[Array.IndexOf(args, "-force_key_frames") + 1]);
    }

    [Fact]
    public void PlanRejectsRenditionThatWouldUpscale()
    {
        var video = new VideoRendition("1440p", 2560, 1440, Preset, false, "h264", "libx264");
        var request = new PackageRequest("/in/source.mp4", LandscapeSource(), PlanWith([video]), "/out", null, 10, 0);

        Assert.Throws<InvalidDataException>(() => PlanRules.Validate(request));
    }

    [Fact]
    public void MasterPlaylistListsSdrH264FirstWithMeasuredBandwidth()
    {
        var sdr = new VideoMeasure("sdr.m3u8", 1080, 1920, "avc1.64001e", 23.976, "SDR", 0, 4,
            new SegmentStats([2.0, 2.0], [1000L, 500L]));
        var hdr = new VideoMeasure("hdr.m3u8", 1080, 1920, "hvc1.2.4.L153.B0", 23.976, "PQ", 0, 4,
            new SegmentStats([2.0, 2.0], [1000L, 500L]));
        var audio = new AudioMeasure("aac.m3u8", "aac", "en", "English", true, 2, "mp4a.40.2",
            new SegmentStats([2.0, 2.0], [500L, 500L]));

        var master = MasterPlaylist.Render([hdr, sdr], [audio], []);

        Assert.Contains("BANDWIDTH=6000,AVERAGE-BANDWIDTH=5000,RESOLUTION=1080x1920,CODECS=\"avc1.64001e,mp4a.40.2\"", master);
        Assert.True(master.IndexOf("sdr.m3u8", StringComparison.Ordinal) < master.IndexOf("hdr.m3u8", StringComparison.Ordinal));
    }

    [Fact]
    public void MasterPlaylistToleratesAudioWithOneFewerSegmentThanVideo()
    {
        var video = new VideoMeasure("v.m3u8", 1080, 1920, "avc1.64001e", 23.976, "SDR", 0, 6,
            new SegmentStats([2.0, 2.0, 2.0], [1000L, 1000L, 1000L]));
        var audio = new AudioMeasure("a.m3u8", "aac", "en", "English", true, 2, "mp4a.40.2",
            new SegmentStats([2.0, 2.0], [500L, 500L]));

        var master = MasterPlaylist.Render([video], [audio], []);

        Assert.Contains("BANDWIDTH=6000,AVERAGE-BANDWIDTH=5334,RESOLUTION=1080x1920", master);
    }

    [Fact]
    public void MultichannelSourceIsAcceptedWhenPlannedAsStereoDownmix()
    {
        var video = new VideoRendition("1080p", 1920, 1080, Preset, false, "h264", "libx264");
        var audio = new AudioRendition("stereo_aac_1", 1, "aac", 2, 128, "eng", "Stereo", true, "stereo", null);
        var source = new SourceInfo("mp4", 120, 1_000_000,
            new VideoStream(0, "h264", 1920, 1080, 0, 1, 1, 1920, 1080, 24000, 1001, false, "yuv420p", 8, null, null, null, "tv",
                false, HdrKind.Sdr),
            [new AudioStream(1, "ac3", 5, "5.0", "eng", null, true)], []);
        var plan = new EncodePlan([video], [audio], [], false, false, 0, 24000, 1001, 6, false, false, -16, []);

        PlanRules.Validate(new PackageRequest("/in/source.mp4", source, plan, "/out", null, 10, 0));
    }

    [Fact]
    public void DolbyVisionWithPqBaseIsAcceptedAsAnHdrSource()
    {
        var video = new VideoRendition("hdr_1080p", 1920, 1080, Preset, true, "hevc", "libx265");
        var source = new SourceInfo("mp4", 120, 1_000_000,
            new VideoStream(0, "hevc", 1920, 1080, 0, 1, 1, 1920, 1080, 24, 1, false, "yuv420p10le", 10, "smpte2084",
                "bt2020", "bt2020nc", "tv", false, HdrKind.DolbyVision),
            [], []);
        var plan = new EncodePlan([video], [], [], true, false, 0, 24, 1, 6, false, false, -16, []);

        PlanRules.Validate(new PackageRequest("/in/source.mp4", source, plan, "/out", null, 10, 0));
    }

    [Fact]
    public void ThumbnailTimestampUsesQuarterOfDurationWithinBounds()
    {
        Assert.Equal(10.0, ThumbnailCommand.TimestampSeconds(40), 3);
        Assert.Equal(1.0, ThumbnailCommand.TimestampSeconds(2), 3);
        Assert.Equal(0.25, ThumbnailCommand.TimestampSeconds(0.5), 3);
    }

    [Fact]
    public void WebVttTimestampMapUsesMeasuredStart()
    {
        var text = WebVttPackaging.WithTimestampMap("WEBVTT\n\n00:00.500 --> 00:01.000\nHi\n", 1.0);

        Assert.StartsWith("WEBVTT\nX-TIMESTAMP-MAP=MPEGTS:90000,LOCAL:00:00:00.000\n\n00:00.500", text, StringComparison.Ordinal);
    }

    [Fact]
    public void KeyframeAlignmentRejectsSegmentWithoutKeyframe()
    {
        var keyframes = new List<double> { 0, 2.5 };

        Assert.Throws<InvalidDataException>(() => KeyframeAlignment.Verify(keyframes, [2.0, 2.0], 1.0 / 24));
    }

    [Fact]
    public void ProgressParsesOutTimeMicroseconds()
    {
        Assert.True(ProgressTracker.TryParseOutTime("out_time_us=1500000", out var seconds));
        Assert.Equal(1.5, seconds, 3);
        Assert.False(ProgressTracker.TryParseOutTime("out_time_us=N/A", out _));
    }

    [Fact]
    public void ProbeReportDetectsRotationSideData()
    {
        const string json = "{\"format\":{\"duration\":\"4.0\"},\"streams\":[{\"codec_type\":\"video\",\"codec_name\":\"h264\"," +
            "\"width\":640,\"height\":360,\"side_data_list\":[{\"side_data_type\":\"Display Matrix\",\"rotation\":-90}]}]}";

        var report = ProbeReport.Parse(json);

        Assert.Equal(4.0, report.DurationSeconds, 3);
        Assert.True(report.VideoStreams[0].HasRotation);
    }

    [Fact]
    public void HdrRenditionCarriesMasteringDisplayAndLightLevelsInX265Units()
    {
        var metadata = new HdrMetadata(
            new MasteringDisplay(13250, 34500, 7500, 3000, 34000, 16000, 15635, 16450, 10000000, 50),
            new ContentLight(1000, 400));
        var video = new VideoRendition("hevc_hdr_1080p", 1920, 1080, Preset, true, "hevc", "libx265");
        var source = new SourceInfo("mov,mp4", 120, 1_000_000,
            new VideoStream(0, "hevc", 1920, 1080, 0, 1, 1, 1920, 1080, 24000, 1001, false, "yuv420p10le", 10, "smpte2084", "bt2020",
                "bt2020nc", "tv", false, HdrKind.Hdr10, metadata),
            [], []);

        var args = VideoCommand.Build(new EncodeContext("/in/source.mp4", source, null, PlanWith([video]), 0, "/out"), video);

        Assert.Equal("open-gop=0:scenecut=0:repeat-headers=1:master-display=G(13250,34500)B(7500,3000)R(34000,16000)WP(15635,16450)L(10000000,50):max-cll=1000,400",
            args[Array.IndexOf(args, "-x265-params") + 1]);
    }

    private static EncodePlan PlanWith(IReadOnlyList<VideoRendition> videos) =>
        new(videos, [], [], false, false, 90, 24000, 1001, 6, false, false, -16, []);

    private static SourceInfo PortraitSource() => new("mp4", 120, 1_000_000,
        new VideoStream(0, "h264", 1920, 1080, 90, 1, 1, 1080, 1920, 24000, 1001, false, "yuv420p", 8, null, null, null, "tv",
            false, HdrKind.Sdr),
        [new AudioStream(1, "aac", 2, "stereo", "eng", null, true)], []);

    private static SourceInfo LandscapeSource() => new("mp4", 120, 1_000_000,
        new VideoStream(0, "h264", 1920, 1080, 0, 1, 1, 1920, 1080, 24000, 1001, false, "yuv420p", 8, null, null, null, "tv",
            false, HdrKind.Sdr),
        [new AudioStream(1, "aac", 2, "stereo", "eng", null, true)], []);
}
