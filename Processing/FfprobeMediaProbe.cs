using System.Globalization;

namespace dpOnDotnet.Processing;

public sealed class FfprobeMediaProbe(ProcessingOptions options) : IMediaProbe
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromMinutes(2);

    public async Task<SourceInfo> ProbeAsync(string path, CancellationToken ct)
    {
        var fullPath = Path.GetFullPath(path);
        var sizeBytes = new FileInfo(fullPath).Length;
        var source = ProbeParser.Parse(await RunAsync(StreamArguments(fullPath), ct), sizeBytes);
        if (source.Video.Hdr != HdrKind.Hdr10)
        {
            return source;
        }

        var frameOutput = await RunAsync(FirstFrameArguments(fullPath, source.Video.Index), ct);
        var video = source.Video with { HasHdr10PlusMetadata = ProbeParser.HasHdr10PlusMetadata(frameOutput) };
        return source with { Video = video };
    }

    private async Task<string> RunAsync(string[] arguments, CancellationToken ct)
    {
        var result = await ProcessRunner.RunAsync(options.FfprobePath, arguments, null, ProbeTimeout, ct);
        if (result.ExitCode != 0)
        {
            throw new UnsupportedMediaException($"ffprobe could not read the file. {result.ErrorTail}".TrimEnd());
        }

        return result.Output;
    }

    private static string[] StreamArguments(string path) =>
    [
        "-v", "error",
        "-protocol_whitelist", "file",
        "-print_format", "json",
        "-show_format",
        "-show_streams",
        path,
    ];

    private static string[] FirstFrameArguments(string path, int videoIndex) =>
    [
        "-v", "error",
        "-protocol_whitelist", "file",
        "-print_format", "json",
        "-select_streams", videoIndex.ToString(CultureInfo.InvariantCulture),
        "-read_intervals", "%+#1",
        "-show_frames",
        "-show_entries", "frame=side_data_list",
        path,
    ];
}
