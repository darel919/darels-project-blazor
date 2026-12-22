using dpOnDotnet.Components.Admin.Capabilities;
using dpOnDotnet.Processing;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Components.Admin.EncodingConfig;

public static class EncodingCapabilityGate
{
    public static IReadOnlyList<string> Blockers(EncodingSettings settings, FfmpegCapabilities? capabilities)
    {
        var blockers = new List<string>();
        if (settings.EnableHevc)
        {
            Require(blockers, "HEVC", CapabilityRules.Hevc(capabilities));
        }

        if (settings.EnableAv1)
        {
            Require(blockers, "AV1", CapabilityRules.Av1(capabilities));
        }

        if (settings.EnableHdr)
        {
            Require(blockers, "HDR", CapabilityRules.Hdr(capabilities));
        }

        if (settings.AudioModes.Contains(AudioMode.Ac3))
        {
            Require(blockers, "AC-3 audio", CapabilityRules.Ac3(capabilities));
        }

        return blockers;
    }

    private static void Require(List<string> blockers, string feature, CapabilityCheck check)
    {
        if (!check.Supported)
        {
            blockers.Add($"Cannot enable {feature}: {check.Reason}");
        }
    }
}
