using System.Text.RegularExpressions;

namespace dpOnDotnet.Processing;

public sealed partial class CapabilityDetector(ProcessingOptions options) : ICapabilityDetector
{
    private static readonly TimeSpan ToolTimeout = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim gate = new(1, 1);
    private FfmpegCapabilities? cached;

    public async Task<FfmpegCapabilities> GetAsync(CancellationToken ct)
    {
        if (cached is { } known)
        {
            return known;
        }

        await gate.WaitAsync(ct);
        try
        {
            return cached ??= await DetectAsync(ct);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<FfmpegCapabilities> DetectAsync(CancellationToken ct)
    {
        var ffmpegVersion = ReadFirstLineAsync(options.FfmpegPath, "-version", ct);
        var ffprobeVersion = ReadFirstLineAsync(options.FfprobePath, "-version", ct);
        var encoders = ReadNamesAsync("-encoders", ct);
        var filters = ReadNamesAsync("-filters", ct);
        await Task.WhenAll(ffmpegVersion, ffprobeVersion, encoders, filters);
        return new FfmpegCapabilities(await ffmpegVersion, await ffprobeVersion, await encoders, await filters);
    }

    private async Task<string> ReadFirstLineAsync(string tool, string argument, CancellationToken ct)
    {
        var output = await RunToolAsync(tool, argument, ct);
        return output.Split('\n', 2)[0].Trim();
    }

    private async Task<HashSet<string>> ReadNamesAsync(string argument, CancellationToken ct)
    {
        var output = await RunToolAsync(options.FfmpegPath, argument, ct);
        return ParseNames(output);
    }

    private static async Task<string> RunToolAsync(string tool, string argument, CancellationToken ct)
    {
        var result = await ProcessRunner.RunAsync(tool, [argument], null, ToolTimeout, ct);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"{Path.GetFileName(tool)} {argument} failed: {result.ErrorTail}");
        }

        return result.Output;
    }

    private static HashSet<string> ParseNames(string output) =>
        output.Split('\n')
            .Select(line => Entry().Match(line))
            .Where(match => match.Success)
            .Select(match => match.Groups[2].Value)
            .ToHashSet();

    [GeneratedRegex(@"^\s([A-Za-z.]{2,6})\s+([A-Za-z0-9_]+)\s")]
    private static partial Regex Entry();
}
