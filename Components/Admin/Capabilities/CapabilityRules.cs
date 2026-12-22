using dpOnDotnet.Processing;

namespace dpOnDotnet.Components.Admin.Capabilities;

public sealed record CapabilityCheck(bool Supported, string Reason);

public static class CapabilityRules
{
    private static readonly string[] HardwareEncoders =
        ["h264_videotoolbox", "hevc_videotoolbox", "h264_nvenc", "hevc_nvenc", "h264_qsv", "hevc_qsv", "h264_vaapi", "hevc_vaapi"];

    public static CapabilityCheck H264(FfmpegCapabilities? capabilities) => Encoder(capabilities, "libx264", "H.264 output");

    public static CapabilityCheck Hevc(FfmpegCapabilities? capabilities) => Encoder(capabilities, "libx265", "HEVC output");

    public static CapabilityCheck Aac(FfmpegCapabilities? capabilities) => Encoder(capabilities, "aac", "AAC audio");

    public static CapabilityCheck Ac3(FfmpegCapabilities? capabilities) => Encoder(capabilities, "ac3", "AC-3 audio");

    public static CapabilityCheck HdrEncode(FfmpegCapabilities? capabilities)
    {
        if (capabilities is null)
        {
            return Unknown("HDR output");
        }

        return capabilities.CanEncodeHdr
            ? new CapabilityCheck(true, "libx265 is present, so 10-bit HDR10 output can be encoded.")
            : new CapabilityCheck(false, "HDR output needs libx265, which this FFmpeg build does not include.");
    }

    public static CapabilityCheck ToneMap(FfmpegCapabilities? capabilities)
    {
        if (capabilities is null)
        {
            return Unknown("HDR tone mapping");
        }

        return capabilities.CanToneMap
            ? new CapabilityCheck(true, "zscale and tonemap filters are present, so HDR sources can get an SDR fallback.")
            : new CapabilityCheck(false, "zscale and tonemap filters are missing, so HDR sources cannot get an SDR fallback.");
    }

    public static CapabilityCheck Hdr(FfmpegCapabilities? capabilities)
    {
        var parts = new[] { HdrEncode(capabilities), ToneMap(capabilities) };
        var missing = parts.Where(part => !part.Supported).Select(part => part.Reason).ToList();
        return missing.Count == 0
            ? new CapabilityCheck(true, "HDR10 output and the SDR fallback are both available.")
            : new CapabilityCheck(false, string.Join(' ', missing));
    }

    public static CapabilityCheck Av1(FfmpegCapabilities? capabilities)
    {
        if (capabilities is null)
        {
            return Unknown("AV1 output");
        }

        var encoders = capabilities.Encoders;
        var found = VideoEncoders.Av1Candidates.Where(name => encoders.Contains(name)).ToList();
        return found.Count > 0
            ? new CapabilityCheck(true, $"AV1 encoder present: {string.Join(", ", found)}.")
            : new CapabilityCheck(false, "No AV1 encoder (libsvtav1, libaom-av1 or librav1e) is in this FFmpeg build.");
    }

    public static CapabilityCheck Hardware(FfmpegCapabilities? capabilities)
    {
        if (capabilities is null)
        {
            return Unknown("Hardware encoders");
        }

        var encoders = capabilities.Encoders;
        var found = HardwareEncoders.Where(name => encoders.Contains(name)).ToList();
        return found.Count > 0
            ? new CapabilityCheck(true, $"Present: {string.Join(", ", found)}. This does not prove that a viewer's device can decode the output.")
            : new CapabilityCheck(false, "No hardware encoder detected; software encoders are used.");
    }

    private static CapabilityCheck Encoder(FfmpegCapabilities? capabilities, string name, string label)
    {
        if (capabilities is null)
        {
            return Unknown(label);
        }

        return capabilities.Encoders.Contains(name)
            ? new CapabilityCheck(true, $"{name} encoder is present.")
            : new CapabilityCheck(false, $"{name} encoder is missing from this FFmpeg build, so {label} is unavailable.");
    }

    private static CapabilityCheck Unknown(string label) =>
        new(false, $"{label} cannot be verified because FFmpeg capabilities were not detected.");
}
