using System.Security.Cryptography;
using dpOnDotnet.Processing;
using dpOnDotnet.Processing.Packaging;
using dpOnDotnet.Settings;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class EncodeIntegrationTests : IDisposable
{
    private static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(3);
    private readonly string root = Path.Combine(Path.GetTempPath(), "dp-encode-" + Guid.NewGuid().ToString("N"));
    private readonly ProcessingOptions options = new();
    private readonly EncodePlanner planner = new();

    public EncodeIntegrationTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Landscape_h264_aac_with_text_subtitle_packages()
    {
        RequireFfmpeg();
        var source = await CreateLandscapeAsync();

        var master = await PackageAsync("landscape", source, subtitles: true, info =>
        {
            Assert.Equal(854, info.Video.DisplayWidth);
            Assert.Equal(480, info.Video.DisplayHeight);
            Assert.Single(info.Audio);
            Assert.True(Assert.Single(info.Subtitles).IsText);
        });

        Assert.Contains("TYPE=SUBTITLES", master, StringComparison.Ordinal);
        Assert.Contains("SUBTITLES=\"subs\"", master, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Portrait_23_976_fps_keeps_rational_rate_and_portrait_dimensions()
    {
        RequireFfmpeg();
        var source = await CreatePortraitAsync();

        var master = await PackageAsync("portrait", source, subtitles: false, info =>
        {
            Assert.True(info.IsPortrait);
            Assert.Equal(24000, info.Video.FrameRateNum);
            Assert.Equal(1001, info.Video.FrameRateDen);
        });

        Assert.Contains("RESOLUTION=360x640", master, StringComparison.Ordinal);
        Assert.Contains("FRAME-RATE=23.976", master, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Video_without_audio_packages_without_audio_renditions()
    {
        RequireFfmpeg();
        var source = await CreateSilentAsync();

        var master = await PackageAsync("silent", source, subtitles: false, info => Assert.Empty(info.Audio));

        Assert.DoesNotContain("TYPE=AUDIO", master, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Avi_input_is_probed_and_packages()
    {
        RequireFfmpeg();
        var source = await CreateAviAsync();

        var master = await PackageAsync("legacy", source, subtitles: false, info =>
        {
            Assert.Equal("avi", info.Container);
            Assert.Single(info.Audio);
        });

        Assert.Contains("TYPE=AUDIO", master, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Av1_choice_packages_with_constant_quality()
    {
        RequireFfmpeg();
        var source = await CreateSilentAsync();

        var master = await PackageAsync("av1", source, subtitles: false, _ => { }, VideoCodecChoice.Av1);

        Assert.Contains("av01", master, StringComparison.Ordinal);
    }

    private async Task<string> PackageAsync(string name, string sourcePath, bool subtitles, Action<SourceInfo> inspect,
        VideoCodecChoice codec = VideoCodecChoice.Compatible)
    {
        var capabilities = await new CapabilityDetector(options).GetAsync(CancellationToken.None);
        var source = await new FfprobeMediaProbe(options).ProbeAsync(sourcePath, CancellationToken.None);
        inspect(source);
        var settings = new EncodingSettings { EnableAv1 = codec == VideoCodecChoice.Av1 };
        var presets = planner.Describe(source, settings, capabilities).Sizes
            .Where(size => size.Selected)
            .Select(size => size.PresetName)
            .ToArray();
        Assert.NotEmpty(presets);
        var choices = new EncodeChoices
        {
            PresetNames = presets,
            IncludeOutro = false,
            VideoCodec = codec,
            SubtitleStreamIndexes = subtitles
                ? source.Subtitles.Where(track => track.IsText).Select(track => track.Index).ToArray()
                : [],
        };
        var plan = planner.Plan(source, choices, settings, capabilities);
        Assert.NotEmpty(plan.Videos);
        if (subtitles)
        {
            Assert.NotEmpty(plan.Subtitles);
        }

        var before = await Sha256Async(sourcePath);
        var output = Path.Combine(root, name + "-hls");
        Directory.CreateDirectory(output);
        var result = await new HlsPackager(options).PackageAsync(
            new PackageRequest(sourcePath, source, plan, output, null, 10, 0), (_, _) => { }, CancellationToken.None);

        Assert.Equal(before, await Sha256Async(sourcePath));
        Assert.True(result.DurationSeconds > 0);
        return await AssertPackageAsync(output, plan);
    }

    private static async Task<string> AssertPackageAsync(string output, EncodePlan plan)
    {
        var masterPath = Path.Combine(output, "master.m3u8");
        Assert.True(File.Exists(masterPath), "The master playlist was not written.");
        var master = await File.ReadAllTextAsync(masterPath);
        Assert.StartsWith("#EXTM3U", master, StringComparison.Ordinal);
        foreach (var video in plan.Videos)
        {
            Assert.Contains($"RESOLUTION={video.Width}x{video.Height}", master, StringComparison.Ordinal);
            await AssertRenditionAsync(output, master, video.Name);
        }

        foreach (var audio in plan.Audios)
        {
            await AssertRenditionAsync(output, master, audio.Name);
        }

        foreach (var subtitle in plan.Subtitles)
        {
            Assert.True(File.Exists(Path.Combine(output, subtitle.Name + ".m3u8")), "A subtitle playlist is missing.");
            Assert.True(File.Exists(Path.Combine(output, subtitle.Name + ".vtt")), "A subtitle file is missing.");
        }

        return master;
    }

    private static async Task AssertRenditionAsync(string output, string master, string name)
    {
        var playlistPath = Path.Combine(output, name + ".m3u8");
        Assert.True(File.Exists(playlistPath), $"The {name} playlist is missing.");
        Assert.Contains(name + ".m3u8", master, StringComparison.Ordinal);
        var playlist = MediaPlaylist.Parse(await File.ReadAllTextAsync(playlistPath));
        Assert.True(playlist.EndList, $"The {name} playlist has no end marker.");
        Assert.True(playlist.Vod, $"The {name} playlist is not VOD.");
        Assert.NotEmpty(playlist.Segments);
        foreach (var segment in playlist.Segments)
        {
            var segmentPath = Path.Combine(output, segment.Uri);
            Assert.True(File.Exists(segmentPath), $"The {name} segment {segment.Uri} is missing.");
            Assert.True(new FileInfo(segmentPath).Length > 0, $"The {name} segment {segment.Uri} is empty.");
        }
    }

    private Task<string> CreateLandscapeAsync()
    {
        var subtitle = Path.Combine(root, "landscape.srt");
        File.WriteAllText(subtitle, "1\n00:00:00,500 --> 00:00:02,000\nHello encode\n");
        return CreateAsync(Path.Combine(root, "landscape.mp4"),
            "-f", "lavfi", "-i", "testsrc2=size=854x480:rate=30:duration=3",
            "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000:duration=3",
            "-i", subtitle,
            "-map", "0:v:0", "-map", "1:a:0", "-map", "2:s:0",
            "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-b:a", "96k", "-c:s", "mov_text");
    }

    private Task<string> CreatePortraitAsync() => CreateAsync(Path.Combine(root, "portrait.mp4"),
        "-f", "lavfi", "-i", "testsrc2=size=360x640:rate=24000/1001:duration=3",
        "-f", "lavfi", "-i", "sine=frequency=550:sample_rate=48000:duration=3",
        "-map", "0:v:0", "-map", "1:a:0",
        "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", "-c:a", "aac");

    private Task<string> CreateSilentAsync() => CreateAsync(Path.Combine(root, "silent.mp4"),
        "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=25:duration=2",
        "-map", "0:v:0", "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p");

    private Task<string> CreateAviAsync() => CreateAsync(Path.Combine(root, "legacy.avi"),
        "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=30:duration=3",
        "-f", "lavfi", "-i", "sine=frequency=330:sample_rate=44100:duration=3",
        "-map", "0:v:0", "-map", "1:a:0", "-c:v", "mpeg4", "-q:v", "4", "-c:a", "pcm_s16le");

    private static async Task<string> CreateAsync(string output, params string[] arguments)
    {
        var args = new[] { "-hide_banner", "-nostdin", "-y", "-loglevel", "error" }.Concat(arguments).Append(output);
        var result = await ProcessRunner.RunAsync("ffmpeg", args, null, RunTimeout, CancellationToken.None);
        Assert.True(result.ExitCode == 0, result.ErrorTail);
        return output;
    }

    private static void RequireFfmpeg()
    {
        var directories = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var tool in new[] { "ffmpeg", "ffprobe" })
        {
            Assert.SkipWhen(!directories.Any(directory => File.Exists(Path.Combine(directory, tool))), $"{tool} is not on PATH.");
        }
    }

    private static async Task<string> Sha256Async(string path)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream));
    }
}
