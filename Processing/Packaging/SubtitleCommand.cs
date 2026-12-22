namespace dpOnDotnet.Processing.Packaging;

internal static class SubtitleCommand
{
    public static string[] Build(EncodeContext context, SubtitleRendition subtitle)
    {
        var args = FfmpegArgs.Base("error");
        FfmpegArgs.AddInput(args, context.SourcePath);
        args.AddRange(["-map", $"0:{subtitle.SourceIndex}", "-c:s", "webvtt", "-f", "webvtt",
            context.OutputPath(RenditionNames.Vtt(subtitle.Name))]);
        return args.ToArray();
    }
}
