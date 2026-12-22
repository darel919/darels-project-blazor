namespace dpOnDotnet.Processing.Packaging;

internal static class AudioCommand
{
    public static string[] Build(EncodeContext context, AudioRendition audio, string? loudness)
    {
        var args = FfmpegArgs.Base("error");
        AddMapping(args, context, audio, loudness);
        args.AddRange(Codec(audio));
        args.AddRange(FfmpegArgs.Threads(context.Threads));
        args.AddRange(FfmpegArgs.HlsAudio(audio.Name, context.OutputDirectory, context.Plan.SegmentSeconds));
        return args.ToArray();
    }

    public static string[] Measure(EncodeContext context, AudioRendition audio, string measureFilter)
    {
        var args = FfmpegArgs.Base("info");
        FfmpegArgs.AddInput(args, context.SourcePath);
        var chain = AudioFilters.Chain(audio, context.AudioAt(audio.SourceIndex), measureFilter);
        args.AddRange(["-map", $"0:{audio.SourceIndex}", "-vn", "-af", chain, "-f", "null", "-"]);
        return args.ToArray();
    }

    private static void AddMapping(List<string> args, EncodeContext context, AudioRendition audio, string? loudness)
    {
        FfmpegArgs.AddInput(args, context.SourcePath);
        if (context.Outro is { } outro)
        {
            FfmpegArgs.AddInput(args, outro.Path);
            args.AddRange(["-filter_complex", OutroGraph.Audio(context, outro, audio, loudness), "-map", "[a]", "-vn"]);
            return;
        }

        args.AddRange(["-map", $"0:{audio.SourceIndex}", "-vn"]);
        if (audio.Codec != "copy")
        {
            args.AddRange(["-af", AudioFilters.Chain(audio, context.AudioAt(audio.SourceIndex), loudness)]);
        }
    }

    private static string[] Codec(AudioRendition audio) => audio.Codec switch
    {
        "aac" => new[] { "-c:a", "aac", "-profile:a", "aac_low", "-b:a", $"{audio.BitrateKbps}k" },
        "ac3" => new[] { "-c:a", "ac3", "-b:a", $"{audio.BitrateKbps}k" },
        _ => new[] { "-c:a", "copy" },
    };
}
