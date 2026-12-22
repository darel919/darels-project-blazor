namespace dpOnDotnet.Processing.Packaging;

internal static class SampleDecode
{
    private const string SampleSeconds = "5";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    public static async Task VerifyAsync(ProcessingOptions options, string playlist, CancellationToken ct)
    {
        string[] arguments =
        [
            "-hide_banner", "-nostdin", "-v", "error", "-xerror", "-allowed_extensions", "ALL", "-protocol_whitelist", "file",
            "-i", playlist, "-t", SampleSeconds, "-f", "null", "-",
        ];
        var result = await ProcessRunner.RunAsync(options.FfmpegPath, arguments, null, Timeout, ct);
        OutputCheck.That(result.ExitCode == 0, "A packaged rendition could not be decoded.");
    }
}
