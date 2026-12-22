using dpOnDotnet.Processing;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobStateWriter(IJobStore store, IJobEvents events, TimeProvider clock)
{
    public async Task<ProcessingJob> ChangeAsync(ProcessingJob current, JobState to, Func<ProcessingJob, ProcessingJob> apply,
        CancellationToken ct)
    {
        if (!JobTransitions.CanMove(current.State, to))
        {
            throw new ConflictException($"A job cannot move from {current.State} to {to}.");
        }

        var next = apply(current) with { State = to, UpdatedAt = clock.GetUtcNow() };
        var saved = await store.SaveAsync(next, current.State, ct);
        events.Publish(saved);
        return saved;
    }

    public Task<ProcessingJob> ChangeAsync(ProcessingJob current, JobState to, CancellationToken ct) =>
        ChangeAsync(current, to, job => job, ct);

    public async Task<ProcessingJob?> TryChangeAsync(ProcessingJob current, JobState to, Func<ProcessingJob, ProcessingJob> apply,
        CancellationToken ct)
    {
        try
        {
            return await ChangeAsync(current, to, apply, ct);
        }
        catch (ConflictException)
        {
            return null;
        }
    }

    public async Task<ProcessingJob> RequireAsync(string jobId, CancellationToken ct) =>
        await store.FindAsync(jobId, ct) ?? throw new KeyNotFoundException("The job was not found.");
}
