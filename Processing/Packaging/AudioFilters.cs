using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Packaging;

internal static class AudioFilters
{
    private const string Limiter = "alimiter=limit=0.95";
    private const string StandardFivePointOne = "pan=stereo|c0=c0+0.707*c2+0.707*c4|c1=c1+0.707*c2+0.707*c5";
    private const string DialogueFivePointOne = "pan=stereo|c0=c0+c2+0.5*c4|c1=c1+c2+0.5*c5";
    private const string StandardSevenPointOne = "pan=stereo|c0=c0+0.707*c2+0.5*c4+0.5*c6|c1=c1+0.707*c2+0.5*c5+0.5*c7";
    private const string DialogueSevenPointOne = "pan=stereo|c0=c0+c2+0.5*c4+0.5*c6|c1=c1+c2+0.5*c5+0.5*c7";

    public static string Chain(AudioRendition audio, AudioStream source, string? finalStage)
    {
        var stages = new List<string> { Mix(audio, source) };
        if (finalStage is not null)
        {
            stages.Add(finalStage);
        }

        return string.Join(',', stages);
    }

    public static string Normalize(AudioRendition audio) =>
        $"aformat=sample_fmts=fltp:sample_rates=48000:channel_layouts={LayoutName(audio.Channels)},asetpts=PTS-STARTPTS";

    public static string LayoutName(int channels) => channels switch
    {
        1 => "mono",
        2 => "stereo",
        6 => "5.1",
        8 => "7.1",
        _ => throw new InvalidDataException("An audio channel count is not supported."),
    };

    private static string Mix(AudioRendition audio, AudioStream source)
    {
        if (audio.Channels == 2 && source.Channels == 6)
        {
            return $"{FivePointOne(audio.Downmix)},{Limiter}";
        }

        if (audio.Channels == 2 && source.Channels == 8)
        {
            return $"{SevenPointOne(audio.Downmix)},{Limiter}";
        }

        return $"aformat=channel_layouts={LayoutName(audio.Channels)}";
    }

    private static string FivePointOne(StereoDownmix? downmix) =>
        downmix == StereoDownmix.DialogueFocused ? DialogueFivePointOne : StandardFivePointOne;

    private static string SevenPointOne(StereoDownmix? downmix) =>
        downmix == StereoDownmix.DialogueFocused ? DialogueSevenPointOne : StandardSevenPointOne;
}
