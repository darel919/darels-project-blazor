namespace dpOnDotnet.Processing.Packaging;

internal static class Probing
{
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromMinutes(5);

    public static async Task<ProbeReport> DescribeAsync(ProcessingOptions options, string path, CancellationToken ct) =>
        ProbeReport.Parse(await ReadAsync(options, ProbeCommand.Describe(path), ReadTimeout, ct));

    public static async Task<ProbeReport> PlaylistAsync(ProcessingOptions options, string playlist, CancellationToken ct) =>
        ProbeReport.Parse(await ReadAsync(options, ProbeCommand.Playlist(playlist), ReadTimeout, ct));

    public static async Task<List<double>> KeyframesAsync(ProcessingOptions options, string playlist, TimeSpan timeout,
        CancellationToken ct)
    {
        var keyframes = new List<double>();
        var result = await ProcessRunner.RunAsync(options.FfprobePath, ProbeCommand.Keyframes(playlist),
            line => Collect(keyframes, line), timeout, ct);
        Require(result);
        return keyframes;
    }

    private static async Task<string> ReadAsync(ProcessingOptions options, string[] args, TimeSpan timeout, CancellationToken ct)
    {
        var result = await ProcessRunner.RunAsync(options.FfprobePath, args, null, timeout, ct);
        Require(result);
        return result.Output;
    }

    private static void Require(ProcessResult result)
    {
        if (result.ExitCode != 0)
        {
            throw new InvalidDataException("The rendition could not be read by ffprobe.");
        }
    }

    private static void Collect(List<double> keyframes, string line)
    {
        if (KeyframeAlignment.TryParse(line, out var time))
        {
            keyframes.Add(time);
        }
    }
}
