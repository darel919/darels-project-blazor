namespace dpOnDotnet.Processing.Packaging;

internal static class VideoFilters
{
    public const string ToneMapChain =
        "zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p";

    public static string Chain(VideoRendition video, EncodePlan plan) => string.Join(',', Stages(video, plan));

    public static string OutroChain(VideoRendition video, EncodePlan plan, VideoStream source) => string.Join(',', new[]
    {
        $"scale={video.Width}:{video.Height}:force_original_aspect_ratio=decrease",
        $"pad={video.Width}:{video.Height}:(ow-iw)/2:(oh-ih)/2:black",
        "setsar=1",
        $"fps={plan.FrameRateNum}/{plan.FrameRateDen}",
        video.Hdr ? SdrOutroToHdr.Chain(source) : $"format={PixelFormat(video)}",
        "setpts=PTS-STARTPTS",
    });

    public static string PixelFormat(VideoRendition video) => video.Hdr ? "yuv420p10le" : "yuv420p";

    private static IEnumerable<string> Stages(VideoRendition video, EncodePlan plan)
    {
        if (plan.Deinterlace)
        {
            yield return "yadif=deint=interlaced";
        }

        yield return $"scale={video.Width}:{video.Height}:flags=lanczos";
        yield return "setsar=1";
        if (plan.ToneMap && !video.Hdr)
        {
            yield return ToneMapChain;
        }
        else
        {
            yield return $"format={PixelFormat(video)}";
        }
    }
}
