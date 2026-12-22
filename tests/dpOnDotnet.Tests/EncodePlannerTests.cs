using dpOnDotnet.Processing;
using dpOnDotnet.Settings;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class EncodePlannerTests
{
    private static readonly FfmpegCapabilities FullCapabilities = new("ffmpeg 7", "ffprobe 7",
        new HashSet<string> { "libx264", "libx265", "ac3" }, new HashSet<string> { "zscale", "tonemap" });
    private static readonly EncodingSettings DefaultSettings = new();
    private readonly EncodePlanner planner = new();

    [Fact]
    public void Default_selection_offers_tiers_up_to_1080p_and_never_preselects_1440p_or_2160p()
    {
        var options = planner.Describe(Source(Video(1920, 1080)), DefaultSettings, FullCapabilities);

        string[] listed = ["360p", "480p", "720p", "1080p"];
        Assert.Equal(listed, options.Sizes.Select(size => size.PresetName));
        Assert.Equal(listed, options.Sizes.Where(size => size.Selected).Select(size => size.PresetName));
        var top = Assert.Single(options.Sizes, size => size.Default);
        Assert.Equal((1920, 1080), (top.Width, top.Height));
    }

    [Fact]
    public void Sources_below_1080p_never_offer_1080p_by_landscape_or_portrait_display_size()
    {
        foreach (var video in new[] { Video(1280, 720), Video(720, 1280) })
        {
            var names = planner.Describe(Source(video), DefaultSettings, FullCapabilities).Sizes.Select(size => size.PresetName);
            Assert.DoesNotContain("1080p", names);
        }
    }

    [Fact]
    public void Portrait_and_rotated_sources_keep_portrait_dimensions_for_the_1080p_tier()
    {
        var native = planner.Describe(Source(Video(1080, 1920)), DefaultSettings, FullCapabilities).Sizes.Single(size => size.Default);
        var rotated = planner.Describe(Source(Video(1920, 1080, rotation: 90)), DefaultSettings, FullCapabilities).Sizes.Single(size => size.Default);

        Assert.Equal((1080, 1920), (native.Width, native.Height));
        Assert.Equal((1080, 1920), (rotated.Width, rotated.Height));
    }

    [Fact]
    public void Source_smaller_than_the_lowest_tier_gets_one_source_sized_default_without_upscaling()
    {
        var size = Assert.Single(planner.Describe(Source(Video(320, 180)), DefaultSettings, FullCapabilities).Sizes);

        Assert.Equal("source", size.PresetName);
        Assert.Equal((320, 180), (size.Width, size.Height));
        Assert.True(size.Default);
    }

    [Fact]
    public void Enabled_1440p_is_offered_for_a_large_source_but_never_preselected()
    {
        var presets = EncodingSettings.DefaultPresets
            .Select(preset => preset.Name == "1440p" ? preset with { Enabled = true } : preset)
            .ToList();
        var settings = DefaultSettings with { Presets = presets };

        var tier = planner.Describe(Source(Video(2560, 1440)), settings, FullCapabilities).Sizes.Single(size => size.PresetName == "1440p");

        Assert.False(tier.Selected);
    }

    [Fact]
    public void Surround_track_offers_aac_ac3_and_original_and_plans_copy_with_a_stereo_fallback()
    {
        var source = Source(Video(1920, 1080), Surround());
        var options = planner.Describe(source, DefaultSettings, FullCapabilities);
        var plan = planner.Plan(source, new EncodeChoices { PresetNames = ["1080p"], AudioMode = AudioMode.Original }, DefaultSettings, FullCapabilities);

        AudioMode[] modes = [AudioMode.Aac, AudioMode.Original, AudioMode.Ac3];
        Assert.True(options.IsSurround51);
        Assert.Equal(modes, options.AudioModes);
        Assert.Collection(plan.Audios,
            copy =>
            {
                Assert.Equal("copy", copy.Codec);
                Assert.Equal(6, copy.Channels);
                Assert.Equal("surround", copy.GroupId);
            },
            stereo =>
            {
                Assert.Equal("aac", stereo.Codec);
                Assert.Equal(2, stereo.Channels);
                Assert.Equal("stereo", stereo.GroupId);
                Assert.True(stereo.IsDefault);
            });
    }

    [Fact]
    public void Original_is_unavailable_with_a_reason_when_the_surround_codec_cannot_be_copied_into_hls()
    {
        var options = planner.Describe(Source(Video(1920, 1080), Surround(codec: "opus")), DefaultSettings, FullCapabilities);

        Assert.DoesNotContain(AudioMode.Original, options.AudioModes);
        Assert.Contains("opus", options.UnavailableAudioModes[AudioMode.Original]);
    }

    [Fact]
    public void Hdr10_source_offers_hdr_and_plans_hevc_hdr_renditions_with_sdr_fallback()
    {
        var source = Source(Video(1920, 1080, HdrKind.Hdr10, "smpte2084"));
        var choices = new EncodeChoices { PresetNames = ["1080p"], Hdr = true };

        Assert.True(planner.Describe(source, DefaultSettings, FullCapabilities).HdrAvailable);
        var plan = planner.Plan(source, choices, DefaultSettings, FullCapabilities);

        string[] names = ["h264_1080p", "hevc_hdr_1080p"];
        Assert.Equal(names, plan.Videos.Select(video => video.Name));
        Assert.True(plan.ToneMap);
    }

    [Fact]
    public void Hdr_choice_is_rejected_for_sdr_and_for_unverified_sources()
    {
        var choices = new EncodeChoices { PresetNames = ["1080p"], Hdr = true };
        var unverified = Source(Video(1920, 1080, HdrKind.Unknown, "unknown"));

        Assert.Throws<PlanException>(() => planner.Plan(Source(Video(1920, 1080)), choices, DefaultSettings, FullCapabilities));
        Assert.Throws<PlanException>(() => planner.Plan(unverified, choices, DefaultSettings, FullCapabilities));
    }

    [Fact]
    public void Hevc_and_av1_are_offered_only_when_enabled_and_their_encoder_exists()
    {
        var settings = DefaultSettings with { EnableHevc = true, EnableAv1 = true };
        var withAv1 = new FfmpegCapabilities("ffmpeg 7", "ffprobe 7", new HashSet<string> { "libx264", "libx265", "libsvtav1" },
            new HashSet<string>());

        var options = planner.Describe(Source(Video(1920, 1080)), settings, withAv1);
        var withoutEncoder = planner.Describe(Source(Video(1920, 1080)), settings, FullCapabilities);

        VideoCodecChoice[] offered = [VideoCodecChoice.Compatible, VideoCodecChoice.Hevc, VideoCodecChoice.Av1];
        Assert.Equal(offered, options.VideoCodecs);
        Assert.DoesNotContain(VideoCodecChoice.Av1, withoutEncoder.VideoCodecs);
        Assert.Contains("libsvtav1", withoutEncoder.UnavailableVideoCodecs[VideoCodecChoice.Av1]);
    }

    [Fact]
    public void Missing_hevc_encoder_falls_back_to_h264_with_a_warning_only_when_configured()
    {
        var source = Source(Video(1920, 1080));
        var choices = new EncodeChoices { PresetNames = ["1080p"], VideoCodec = VideoCodecChoice.Hevc };
        var h264Only = new FfmpegCapabilities("ffmpeg 7", "ffprobe 7", new HashSet<string> { "libx264" }, new HashSet<string>());
        var settings = DefaultSettings with { EnableHevc = true };

        var plan = planner.Plan(source, choices, settings, h264Only);

        Assert.All(plan.Videos, video => Assert.Equal("h264", video.Codec));
        Assert.Contains(plan.Warnings, warning => warning.Contains("H.264"));
        Assert.Throws<PlanException>(() => planner.Plan(source, choices, settings with { EncoderFallback = EncoderFallback.None }, h264Only));
    }

    [Fact]
    public void Original_audio_forces_the_outro_off_with_a_warning()
    {
        var source = Source(Video(1920, 1080), Surround());
        var choices = new EncodeChoices { PresetNames = ["1080p"], AudioMode = AudioMode.Original, IncludeOutro = true };

        var plan = planner.Plan(source, choices, DefaultSettings, FullCapabilities);

        Assert.False(plan.IncludeOutro);
        Assert.Contains(plan.Warnings, warning => warning.Contains("outro"));
    }

    [Fact]
    public void Plan_rejects_outputs_that_would_upscale_and_empty_selections()
    {
        var source = Source(Video(1280, 720));

        Assert.Throws<PlanException>(() => planner.Plan(source, new EncodeChoices { PresetNames = ["1080p"] }, DefaultSettings, FullCapabilities));
        Assert.Throws<PlanException>(() => planner.Plan(source, new EncodeChoices { PresetNames = [] }, DefaultSettings, FullCapabilities));
    }

    private static VideoStream Video(int width, int height, HdrKind hdr = HdrKind.Sdr, string? transfer = null, int rotation = 0)
    {
        var portrait = rotation is 90 or 270;
        var primaries = hdr == HdrKind.Sdr ? "bt709" : "bt2020";
        return new VideoStream(0, "h264", width, height, rotation, 1, 1, portrait ? height : width, portrait ? width : height,
            24, 1, false, "yuv420p10le", 10, transfer, primaries, "bt2020nc", "tv", false, hdr);
    }

    private static AudioStream Surround(string codec = "aac") => new(1, codec, 6, "5.1", "eng", "English 5.1", true);

    private static SourceInfo Source(VideoStream video, params AudioStream[] audio) =>
        new("mov,mp4", 120, 1L << 30, video, audio, []);
}
