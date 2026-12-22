using dpOnDotnet.Processing;

namespace dpOnDotnet.Processing.Jobs;

public sealed class SourceVerifier(IMediaProbe probe)
{
    private const string MissingMessage = "The uploaded original is missing. Upload the file again.";
    private const string ChangedMessage = "The original file changed after upload. Upload the file again.";

    public async Task<SourceInfo> VerifyAsync(ProcessingJob job, CancellationToken ct)
    {
        var path = job.SourcePath;
        if (path is null || !File.Exists(path))
        {
            throw new JobFailure(MissingMessage);
        }

        var source = await ProbeAsync(path, ct);
        var digest = await FileDigest.ComputeAsync(path, ct);
        if (digest.Bytes != job.SourceBytes
            || !string.Equals(digest.Sha256, job.SourceSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new JobFailure(ChangedMessage);
        }

        return source;
    }

    private async Task<SourceInfo> ProbeAsync(string path, CancellationToken ct)
    {
        try
        {
            return await probe.ProbeAsync(path, ct);
        }
        catch (UnsupportedMediaException)
        {
            throw new JobFailure("The original no longer reads as supported video.");
        }
    }
}
