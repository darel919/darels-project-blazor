using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobPlanning(IEncodePlanner planner, ICapabilityDetector capabilities, ISettingsStore settings,
    JobStateWriter writer, JobWakeSignal wake, IAuditLog audit, IProjectStore projects)
{
    public async Task<AvailableOptions> OptionsAsync(string jobId, CancellationToken ct)
    {
        var job = await writer.RequireAsync(jobId, ct);
        var source = job.Source ?? throw new ConflictException("The file has not been inspected yet.");
        var current = await settings.CurrentAsync(ct);
        var caps = await capabilities.GetAsync(ct);
        return planner.Describe(source, current.Settings, caps);
    }

    public async Task<ProcessingJob> SubmitAsync(string jobId, EncodeChoices choices, string actor, CancellationToken ct)
    {
        var job = await writer.RequireAsync(jobId, ct);
        if (job.State != JobState.AwaitingOptions || job.Source is null)
        {
            throw new ConflictException("Options can only be submitted while the file is waiting for options.");
        }

        var project = await projects.FindAsync(job.ProjectId, ct);
        if (project is null || project.CategoryIds.Count == 0)
        {
            throw new ConflictException("Add a title and category before processing.");
        }

        var current = await settings.CurrentAsync(ct);
        var caps = await capabilities.GetAsync(ct);
        var plan = planner.Plan(job.Source, choices, current.Settings, caps);
        var queued = await writer.ChangeAsync(job, JobState.Queued,
            latest => latest with
            {
                Choices = choices,
                SettingsSnapshot = current.Settings,
                SettingsVersion = current.Version,
                Warnings = plan.Warnings,
                Stage = "Queued",
                Progress = null,
                Error = null,
            }, ct);
        await audit.WriteAsync(actor, "job.submit", jobId, "queued", $"settings version {current.Version}", ct);
        wake.Notify();
        return queued;
    }
}
