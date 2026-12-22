using dpOnDotnet.Processing;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Jobs;

public sealed record JobDto(string Id, string ProjectId, string State, string Stage, double? Progress, string? Error,
    IReadOnlyList<string> Warnings, string FileName, int? AssetVersion, int Attempts, DateTimeOffset UpdatedAt)
{
    public static JobDto From(ProcessingJob job) =>
        new(job.Id, job.ProjectId, JobJson.Name(job.State), job.Stage, job.Progress, job.Error, job.Warnings,
            job.FileName, job.AssetVersion, job.Attempts, job.UpdatedAt);
}

public sealed record CreateUploadRequest(string? ProjectId, string Title, string Description, string CategoryId, string Creator,
    DateTimeOffset RecordedAt, string FileName, long Size);

public sealed record CreatedUploadDto(string JobId, string ProjectId);

public sealed record OptionDefaults(VideoCodecChoice VideoCodec, bool Hdr, AudioMode AudioMode, bool IncludeOutro,
    IReadOnlyList<int> AudioStreamIndexes, IReadOnlyList<int> SubtitleStreamIndexes);

public sealed record JobOptionsDto(SourceInfo Source, AvailableOptions Options, OptionDefaults Defaults);
