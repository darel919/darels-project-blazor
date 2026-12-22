using System.ComponentModel;
using dpOnDotnet.Processing;

namespace dpOnDotnet.Components.Admin.Capabilities;

public sealed record CapabilityProbeResult(FfmpegCapabilities? Capabilities, string? Failure);

public static class CapabilityProbe
{
    public static async Task<CapabilityProbeResult> ReadAsync(ICapabilityDetector detector, CancellationToken ct)
    {
        try
        {
            return new CapabilityProbeResult(await detector.GetAsync(ct), null);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or TimeoutException or IOException)
        {
            return new CapabilityProbeResult(
                null,
                $"FFmpeg or ffprobe could not run ({exception.GetType().Name}). Check the FFmpeg installation and the Processing paths.");
        }
    }
}
