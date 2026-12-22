namespace dpOnDotnet.Processing.Packaging;

internal static class ThumbnailRenderer
{
    private static readonly TimeSpan RenderTimeout = TimeSpan.FromMinutes(5);

    public static async Task RenderAsync(ProcessingOptions options, string sourcePath, SourceInfo source, string outputPath,
        CancellationToken ct)
    {
        var partialPath = Path.ChangeExtension(outputPath, ".partial.jpg");
        try
        {
            var seconds = ThumbnailCommand.TimestampSeconds(source.DurationSeconds);
            var args = ThumbnailCommand.Build(sourcePath, source, seconds, partialPath);
            var result = await ProcessRunner.RunAsync(options.FfmpegPath, args, null, RenderTimeout, ct);
            if (result.ExitCode != 0)
            {
                throw new UnsupportedMediaException(
                    $"Thumbnail generation failed (ffmpeg exit code {result.ExitCode}): {SafeDiagnostics.Summarize(result.ErrorTail, new[] { sourcePath, outputPath })}");
            }

            await VerifyAsync(options, partialPath, ct);
            File.Move(partialPath, outputPath, overwrite: true);
        }
        finally
        {
            File.Delete(partialPath);
        }
    }

    private static async Task VerifyAsync(ProcessingOptions options, string path, CancellationToken ct)
    {
        var report = await Probing.DescribeAsync(options, path, ct);
        var image = OutputCheck.SingleStream(report.VideoStreams, "thumbnail");
        OutputCheck.That(image.Width > 0 && image.Height > 0 && Math.Max(image.Width, image.Height) <= ThumbnailCommand.MaxLongEdge,
            "The thumbnail size is invalid.");
    }
}
