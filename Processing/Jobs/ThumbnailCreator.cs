using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using Microsoft.Extensions.Logging;

namespace dpOnDotnet.Processing.Jobs;

public sealed class ThumbnailCreator(IMediaStorage storage, IHlsPackager packager, ILogger<ThumbnailCreator> log)
{
    public const string FailedWarning = "A thumbnail could not be generated. Add one manually.";

    public async Task<string?> CreateIfMissingAsync(ProcessingJob job, string sourceFile, SourceInfo source, CancellationToken ct)
    {
        if (storage.ResolveThumbnail(job.ProjectId) is not null)
        {
            return null;
        }

        var staged = Path.Combine(storage.StagingDirectory(job.Id), JobLimits.ThumbnailFileName);
        try
        {
            await packager.CreateThumbnailAsync(sourceFile, source, staged, ct);
            return null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.LogWarning(exception, "Thumbnail generation failed for job {JobId}.", job.Id);
            File.Delete(staged);
            return FailedWarning;
        }
    }
}
