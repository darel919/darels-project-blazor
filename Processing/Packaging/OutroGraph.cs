using System.Globalization;

namespace dpOnDotnet.Processing.Packaging;

internal static class OutroGraph
{
    public static string Video(EncodeContext context, VideoRendition video)
    {
        var main = $"[0:{context.Source.Video.Index}]{VideoFilters.Chain(video, context.Plan)}[main]";
        var outro = $"[1:v:0]{VideoFilters.OutroChain(video, context.Plan, context.Source.Video)}[outro]";
        return $"{main};{outro};[main][outro]concat=n=2:v=1:a=0[v]";
    }

    public static string Audio(EncodeContext context, OutroInfo outro, AudioRendition audio, string? loudness)
    {
        var source = context.AudioAt(audio.SourceIndex);
        var main = $"[0:{source.Index}]{AudioFilters.Chain(audio, source, loudness)},{AudioFilters.Normalize(audio)}[main]";
        var outroAudio = OutroAudio(outro, audio);
        return $"{main};{outroAudio}[outro];[main][outro]concat=n=2:v=0:a=1[a]";
    }

    private static string OutroAudio(OutroInfo outro, AudioRendition audio)
    {
        if (outro.HasAudio)
        {
            return $"[1:a:0]{AudioFilters.Normalize(audio)}";
        }

        var duration = outro.DurationSeconds.ToString("0.000", CultureInfo.InvariantCulture);
        return $"anullsrc=channel_layout={AudioFilters.LayoutName(audio.Channels)}:sample_rate=48000:duration={duration}";
    }
}
