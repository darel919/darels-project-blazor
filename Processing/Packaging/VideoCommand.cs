namespace dpOnDotnet.Processing.Packaging;

internal static class VideoCommand
{
    public static string[] Build(EncodeContext context, VideoRendition video)
    {
        var args = FfmpegArgs.Base("error");
        FfmpegArgs.AddInput(args, context.SourcePath);
        if (context.Outro is { } outro)
        {
            FfmpegArgs.AddInput(args, outro.Path);
            args.AddRange(["-filter_complex", OutroGraph.Video(context, video), "-map", "[v]"]);
        }
        else
        {
            args.AddRange(["-map", $"0:{context.Source.Video.Index}", "-vf", VideoFilters.Chain(video, context.Plan)]);
        }

        args.Add("-an");
        args.AddRange(VideoEncodeArgs.For(video, context));
        args.AddRange(FfmpegArgs.Threads(context.Threads));
        args.AddRange(FfmpegArgs.HlsVideo(video.Name, context.OutputDirectory, context.Plan.SegmentSeconds, video.Codec is "hevc" or "av1"));
        return args.ToArray();
    }
}
