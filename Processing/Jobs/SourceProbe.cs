using dpOnDotnet.Processing;
using Microsoft.Extensions.Logging;

namespace dpOnDotnet.Processing.Jobs;

public sealed class SourceProbe(IMediaProbe probe, JobStateWriter writer, ILogger<SourceProbe> log)
{
    public async Task<ProcessingJob> InspectAsync(ProcessingJob uploaded, string sourceFile, CancellationToken ct)
    {
        var probing = await writer.ChangeAsync(uploaded, JobState.Probing,
            job => job with { Stage = "Inspecting file", Error = null, Progress = null }, ct);
        try
        {
            var source = await probe.ProbeAsync(sourceFile, ct);
            return await writer.ChangeAsync(probing, JobState.AwaitingOptions,
                job => job with { Source = source, Stage = "Waiting for options" }, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.LogWarning(exception, "Probe failed for job {JobId}.", probing.Id);
            return await writer.ChangeAsync(probing, JobState.Failed,
                job => job with { Error = FailureMessage(exception), Stage = "" }, ct);
        }
    }

    private static string FailureMessage(Exception exception) => exception switch
    {
        UnsupportedOrientationException => exception.Message,
        UnsupportedMediaException => "This file does not contain supported video. Upload a different file.",
        _ => "The file could not be inspected. You can retry.",
    };
}
