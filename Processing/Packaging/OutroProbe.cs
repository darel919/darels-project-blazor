namespace dpOnDotnet.Processing.Packaging;

internal static class OutroProbe
{
    public static async Task<OutroInfo?> ProbeAsync(ProcessingOptions options, string path, SourceInfo source,
        List<string> warnings, CancellationToken ct)
    {
        try
        {
            var outro = await new FfprobeMediaProbe(options).ProbeAsync(path, ct);
            if (outro.IsPortrait != source.IsPortrait)
            {
                warnings.Add("The outro orientation differs from the source; it is scaled and padded without cropping.");
            }

            return new OutroInfo(path, outro.DurationSeconds, outro.Audio.Count > 0, outro.IsPortrait);
        }
        catch (UnsupportedMediaException)
        {
            warnings.Add("The outro could not be read and was skipped.");
            return null;
        }
    }
}
