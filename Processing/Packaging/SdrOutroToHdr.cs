namespace dpOnDotnet.Processing.Packaging;

internal static class SdrOutroToHdr
{
    private const string SdrWhiteNits = "100";

    public static string Chain(VideoStream source)
    {
        var transfer = source.ColorTransfer == "arib-std-b67" ? "arib-std-b67" : "smpte2084";
        return $"zscale=tin=bt709:pin=bt709:min=bt709:rin=tv:t=linear:npl={SdrWhiteNits},format=gbrpf32le," +
            $"zscale=tin=linear:p=bt2020:t={transfer}:m=bt2020nc:r=tv:npl={SdrWhiteNits},format=yuv420p10le";
    }
}
