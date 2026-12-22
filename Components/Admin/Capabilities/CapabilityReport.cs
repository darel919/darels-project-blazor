using dpOnDotnet.Processing;

namespace dpOnDotnet.Components.Admin.Capabilities;

public sealed record CapabilityLine(string Feature, CapabilityCheck Check);

public static class CapabilityReport
{
    public static IReadOnlyList<CapabilityLine> Build(FfmpegCapabilities? capabilities) =>
    [
        new("H.264 video (libx264)", CapabilityRules.H264(capabilities)),
        new("HEVC video (libx265)", CapabilityRules.Hevc(capabilities)),
        new("AV1 video", CapabilityRules.Av1(capabilities)),
        new("HDR10 output", CapabilityRules.HdrEncode(capabilities)),
        new("HDR to SDR tone mapping", CapabilityRules.ToneMap(capabilities)),
        new("AAC audio", CapabilityRules.Aac(capabilities)),
        new("AC-3 5.1 audio", CapabilityRules.Ac3(capabilities)),
        new("Hardware encoders", CapabilityRules.Hardware(capabilities)),
    ];
}
