using dpOnDotnet.Processing;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobService(UploadIntake intake, UploadReceiver receiver, JobPlanning planning, JobLifecycle lifecycle)
    : IJobService
{
    public Task<ProcessingJob> CreateUploadAsync(NewUpload upload, string actor, CancellationToken ct) =>
        intake.CreateAsync(upload, actor, ct);

    public Task UpdateDetailsAsync(string jobId, UploadDetails details, string actor, CancellationToken ct) =>
        intake.UpdateDetailsAsync(jobId, details, actor, ct);

    public Task<ProcessingJob> ReceiveAsync(string jobId, Stream content, string actor, CancellationToken ct) =>
        receiver.ReceiveAsync(jobId, content, actor, ct);

    public Task<AvailableOptions> OptionsAsync(string jobId, CancellationToken ct) =>
        planning.OptionsAsync(jobId, ct);

    public Task<ProcessingJob> SubmitAsync(string jobId, EncodeChoices choices, string actor, CancellationToken ct) =>
        planning.SubmitAsync(jobId, choices, actor, ct);

    public Task CancelAsync(string jobId, string actor, CancellationToken ct) =>
        lifecycle.CancelAsync(jobId, actor, ct);

    public Task RetryAsync(string jobId, string actor, CancellationToken ct) =>
        lifecycle.RetryAsync(jobId, actor, ct);
}
