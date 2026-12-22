using dpOnDotnet.Processing;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class ProbeParserTests
{
    private const string Landscape = """{"index":1,"codec_type":"video","codec_name":"h264","width":1920,"height":1080,"pix_fmt":"yuv420p","avg_frame_rate":"24000/1001","r_frame_rate":"24000/1001","field_order":"progressive"}""";
    private const string Cover = """{"index":0,"codec_type":"video","codec_name":"mjpeg","width":600,"height":600,"disposition":{"attached_pic":1}}""";

    [Fact]
    public void Display_matrix_rotation_swaps_display_dimensions_and_marks_portrait()
    {
        var source = ParseStreams("""{"index":0,"codec_type":"video","codec_name":"h264","width":1920,"height":1080,"pix_fmt":"yuv420p","avg_frame_rate":"30/1","r_frame_rate":"30/1","side_data_list":[{"side_data_type":"Display Matrix","rotation":-90}]}""");

        Assert.Equal(90, source.Video.Rotation);
        Assert.Equal((1080, 1920), (source.Video.DisplayWidth, source.Video.DisplayHeight));
        Assert.True(source.IsPortrait);
    }

    [Fact]
    public void Rotation_that_is_not_a_right_angle_is_rejected_with_its_reason()
    {
        var error = Assert.Throws<UnsupportedOrientationException>(() => ParseStreams("""{"index":0,"codec_type":"video","codec_name":"h264","width":1920,"height":1080,"pix_fmt":"yuv420p","avg_frame_rate":"30/1","r_frame_rate":"30/1","side_data_list":[{"side_data_type":"Display Matrix","rotation":-45}]}"""));

        Assert.Contains("45 degrees", error.Message);
    }

    [Fact]
    public void Attached_pictures_are_not_video_and_stream_indexes_stay_absolute()
    {
        var source = ParseStreams(string.Join(",", Cover, Landscape, Subtitle(3, "hdmv_pgs_subtitle"), Subtitle(4, "subrip")));

        int[] indexes = [3, 4];
        bool[] textFlags = [false, true];
        Assert.Equal(1, source.Video.Index);
        Assert.Equal(indexes, source.Subtitles.Select(subtitle => subtitle.Index));
        Assert.Equal(textFlags, source.Subtitles.Select(subtitle => subtitle.IsText));
    }

    [Fact]
    public void Mastering_display_and_light_level_side_data_convert_to_st2086_code_values()
    {
        var source = ParseStreams("""{"index":0,"codec_type":"video","codec_name":"hevc","width":1920,"height":1080,"pix_fmt":"yuv420p10le","avg_frame_rate":"24/1","r_frame_rate":"24/1","color_transfer":"smpte2084","color_primaries":"bt2020","side_data_list":[{"side_data_type":"Mastering display metadata","red_x":"34000/50000","red_y":"16000/50000","green_x":"13250/50000","green_y":"34500/50000","blue_x":"7500/50000","blue_y":"3000/50000","white_point_x":"15635/50000","white_point_y":"16450/50000","min_luminance":"50/10000","max_luminance":"10000000/10000"},{"side_data_type":"Content light level metadata","max_content":1000,"max_average":400}]}""");

        var metadata = source.Video.Metadata;
        Assert.Equal(new MasteringDisplay(13250, 34500, 7500, 3000, 34000, 16000, 15635, 16450, 10000000, 50), metadata?.Mastering);
        Assert.Equal(new ContentLight(1000, 400), metadata?.ContentLight);
    }

    [Fact]
    public void Audio_only_file_is_rejected_as_unsupported()
    {
        Assert.Throws<UnsupportedMediaException>(() =>
            ParseStreams("""{"index":0,"codec_type":"audio","codec_name":"aac","channels":2}"""));
    }

    [Fact]
    public void Hdr_needs_transfer_evidence_and_bt2020_primaries_alone_are_not_hdr()
    {
        Assert.Equal(HdrKind.Hdr10, ParseHdr("smpte2084", "bt2020"));
        Assert.Equal(HdrKind.Sdr, ParseHdr("bt709", "bt2020"));
        Assert.Equal(HdrKind.Unknown, ParseHdr("unknown", "bt2020"));
    }

    [Fact]
    public void Variable_frame_rate_is_detected_when_average_and_real_rates_differ_by_over_one_percent()
    {
        var variable = ParseStreams(VideoWithRates("25/1", "30/1")).Video;
        var constant = ParseStreams(VideoWithRates("30000/1001", "30/1")).Video;

        Assert.True(variable.IsVariableFrameRate);
        Assert.Equal((25, 1), (variable.FrameRateNum, variable.FrameRateDen));
        Assert.False(constant.IsVariableFrameRate);
    }

    [Fact]
    public void Hdr10_plus_dynamic_metadata_is_detected_only_from_first_frame_side_data()
    {
        const string withDynamic = """{"frames":[{"side_data_list":[{"side_data_type":"HDR Dynamic Metadata SMPTE2094-40 (HDR10+)"}]}]}""";
        const string withoutDynamic = """{"frames":[{"side_data_list":[{"side_data_type":"Mastering display metadata"}]}]}""";

        Assert.True(ProbeParser.HasHdr10PlusMetadata(withDynamic));
        Assert.False(ProbeParser.HasHdr10PlusMetadata(withoutDynamic));
    }

    private static SourceInfo ParseStreams(string streams) =>
        ProbeParser.Parse($$"""{"format":{"format_name":"mov,mp4","duration":"12.5"},"streams":[{{streams}}]}""", 1024);

    private static HdrKind ParseHdr(string transfer, string primaries) =>
        ParseStreams($$"""{"index":0,"codec_type":"video","codec_name":"hevc","width":3840,"height":2160,"pix_fmt":"yuv420p10le","avg_frame_rate":"24/1","r_frame_rate":"24/1","color_transfer":"{{transfer}}","color_primaries":"{{primaries}}"}""").Video.Hdr;

    private static string VideoWithRates(string average, string real) =>
        $$"""{"index":0,"codec_type":"video","codec_name":"h264","width":1280,"height":720,"pix_fmt":"yuv420p","avg_frame_rate":"{{average}}","r_frame_rate":"{{real}}"}""";

    private static string Subtitle(int index, string codec) =>
        $$"""{"index":{{index}},"codec_type":"subtitle","codec_name":"{{codec}}","disposition":{"default":0,"forced":0} }""";
}
