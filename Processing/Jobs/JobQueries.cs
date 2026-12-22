using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobQueries(IJobStore jobs, IJobService service, ISettingsStore settings)
{
    public async Task<JobDto> GetAsync(string jobId, CancellationToken ct)
    {
        var job = await jobs.FindAsync(jobId, ct) ?? throw new KeyNotFoundException("The job was not found.");
        return JobDto.From(job);
    }

    public async Task<JobOptionsDto> GetOptionsAsync(string jobId, CancellationToken ct)
    {
        var job = await jobs.FindAsync(jobId, ct) ?? throw new KeyNotFoundException("The job was not found.");
        var source = job.Source ?? throw new ConflictException("The file has not been inspected yet.");
        var options = await service.OptionsAsync(jobId, ct);
        var current = await settings.CurrentAsync(ct);
        return new JobOptionsDto(source, options, DefaultsFor(source, options, current.Settings));
    }

    private static OptionDefaults DefaultsFor(SourceInfo source, AvailableOptions options, EncodingSettings settings)
    {
        var audioMode = options.AudioModes.Contains(settings.DefaultAudioMode)
            ? settings.DefaultAudioMode
            : options.AudioModes.FirstOrDefault();
        var audioIndexes = source.Audio.Where(stream => stream.IsDefault).Select(stream => stream.Index).ToList();
        if (audioIndexes.Count == 0 && source.Audio.Count > 0)
        {
            audioIndexes.Add(source.Audio[0].Index);
        }

        return new OptionDefaults(
            VideoCodec: VideoCodecChoice.Compatible,
            Hdr: settings.HdrCheckedByDefault && options.HdrAvailable,
            AudioMode: audioMode,
            IncludeOutro: settings.IncludeOutroByDefault,
            AudioStreamIndexes: audioIndexes,
            SubtitleStreamIndexes: []);
    }
}
