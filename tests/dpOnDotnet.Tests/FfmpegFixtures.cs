using System.Globalization;
using System.Security.Cryptography;
using dpOnDotnet.Processing;
using Xunit;

namespace dpOnDotnet.Tests;

internal static class FfmpegFixtures
{
    private static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(3);
    private static readonly ProcessingOptions Options = new();

    public static void RequireOnPath()
    {
        var directories = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var tool in new[] { "ffmpeg", "ffprobe" })
        {
            Assert.SkipWhen(!directories.Any(directory => File.Exists(Path.Combine(directory, tool))), $"{tool} is not on PATH.");
        }
    }

    public static async Task<string> CreateAsync(string output, CancellationToken ct, params string[] arguments)
    {
        var args = new[] { "-hide_banner", "-nostdin", "-y", "-loglevel", "error" }.Concat(arguments).Append(output);
        var result = await ProcessRunner.RunAsync(Options.FfmpegPath, args, null, RunTimeout, ct);
        Assert.True(result.ExitCode == 0, result.ErrorTail);
        return output;
    }

    public static async Task<int> AudioChannelsAsync(string path, CancellationToken ct)
    {
        var output = await ProbeValueAsync(path, "a:0", "channels", ct);
        return int.Parse(output, CultureInfo.InvariantCulture);
    }

    public static Task<string> FieldOrderAsync(string path, CancellationToken ct) =>
        ProbeValueAsync(path, "v:0", "field_order", ct);

    public static async Task<string> Sha256Async(string path, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, ct));
    }

    private static async Task<string> ProbeValueAsync(string path, string selector, string entry, CancellationToken ct)
    {
        string[] arguments =
        [
            "-v", "error", "-select_streams", selector, "-show_entries", $"stream={entry}", "-of", "csv=p=0", path,
        ];
        var result = await ProcessRunner.RunAsync(Options.FfprobePath, arguments, null, RunTimeout, ct);
        Assert.Equal(0, result.ExitCode);
        var values = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();
        return Assert.Single(values);
    }
}
