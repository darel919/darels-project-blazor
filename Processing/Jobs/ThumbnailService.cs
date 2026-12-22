using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Processing.Packaging;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;
using Microsoft.Extensions.Logging;

namespace dpOnDotnet.Processing.Jobs;

public sealed class ThumbnailService(IProjectStore projects, IMediaStorage storage, ProcessingOptions options, IAuditLog audit,
    ILogger<ThumbnailService> log)
{
    private const int MaxLoggedChars = 2000;

    public async Task SetAsync(string projectId, Stream content, string actor, CancellationToken ct)
    {
        if (await projects.FindAsync(projectId, ct) is null)
        {
            throw new KeyNotFoundException("The project was not found.");
        }

        var input = storage.UploadPath(Guid.NewGuid().ToString("N") + "-thumbnail");
        var output = storage.ThumbnailPath(projectId) + "." + Guid.NewGuid().ToString("N") + JobLimits.ThumbnailTempSuffix;
        Directory.CreateDirectory(Path.GetDirectoryName(input)!);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        try
        {
            await CopyInputAsync(content, input, ct);
            await EnsureImageAsync(input, ct);
            await ConvertToJpegAsync(input, output, ct);
            File.Move(output, storage.ThumbnailPath(projectId), overwrite: true);
            await audit.WriteAsync(actor, "project.thumbnail", projectId, "ok", null, ct);
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }

    private static async Task CopyInputAsync(Stream content, string input, CancellationToken ct)
    {
        await using var file = new FileStream(input, FileMode.Create, FileAccess.Write, FileShare.None,
            JobLimits.CopyBufferBytes, FileOptions.Asynchronous);
        await StreamCopier.CopyAsync(content, file, JobLimits.MaxThumbnailBytes, null, ct);
    }

    private static async Task EnsureImageAsync(string input, CancellationToken ct)
    {
        var header = new byte[ImageSignatures.HeaderLength];
        await using var file = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read,
            ImageSignatures.HeaderLength, FileOptions.Asynchronous);
        var read = await file.ReadAsync(header.AsMemory(), ct);
        if (!ImageSignatures.IsSupported(header.AsSpan(0, read)))
        {
            throw new UnsupportedMediaException("Upload a JPEG, PNG, or WebP image.");
        }
    }

    private async Task ConvertToJpegAsync(string input, string output, CancellationToken ct)
    {
        var arguments = new[]
        {
            "-hide_banner", "-nostdin", "-loglevel", "error", "-y", "-protocol_whitelist", "file", "-i", input,
            "-map_metadata", "-1", "-frames:v", "1", "-vf", ThumbnailCommand.Scale(), "-q:v", "3", "-f", "mjpeg", output,
        };
        var result = await RunFfmpegAsync(arguments, ct);
        if (result.ExitCode != 0 || !File.Exists(output))
        {
            log.LogWarning("Thumbnail conversion failed: {Output}", Bounded(result.ErrorTail));
            throw new UnsupportedMediaException("The image could not be converted to JPEG.");
        }
    }

    private async Task<ProcessResult> RunFfmpegAsync(string[] arguments, CancellationToken ct)
    {
        try
        {
            return await ProcessRunner.RunAsync(options.FfmpegPath, arguments, null, JobLimits.ThumbnailTimeout, ct);
        }
        catch (TimeoutException)
        {
            throw new UnsupportedMediaException("The image took too long to convert.");
        }
    }

    private static string Bounded(string text) => text.Length <= MaxLoggedChars ? text : text[..MaxLoggedChars];
}
