using dpOnDotnet.Processing;
using dpOnDotnet.Processing.Jobs;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class JobStopTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "dp-stop-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Graceful_host_stop_mid_encode_leaves_the_job_requeueable_and_publishes_nothing()
    {
        await using var harness = await JobStopHarness.CreateAsync(root, Ct);
        var jobId = await harness.SubmitUploadAsync(Ct);
        var worker = harness.Worker();
        await worker.StartAsync(Ct);
        await harness.Packager.Started.WaitAsync(Ct);

        await worker.StopAsync(Ct);

        var stopped = await harness.Get<IJobStore>().FindAsync(jobId, Ct);
        Assert.Equal(JobState.Processing, stopped!.State);
        Assert.Null(stopped.AssetVersion);
        Assert.False(Directory.Exists(harness.StagingDirectory(jobId)));
        Assert.Null((await harness.FindProjectAsync(Ct))!.AssetVersion);
        Assert.Empty(harness.Storage.PublishedVersions(JobStopHarness.ProjectId));

        await harness.Get<JobReconciler>().ReconcileAsync(DateTimeOffset.MaxValue, Ct);

        var requeued = await harness.Get<IJobStore>().FindAsync(jobId, Ct);
        Assert.Equal(JobState.Queued, requeued!.State);
        Assert.Null(requeued.AssetVersion);
        Assert.Null((await harness.FindProjectAsync(Ct))!.AssetVersion);
    }

    [Fact]
    public async Task Cancel_mid_encode_ends_canceled_without_a_published_version()
    {
        await using var harness = await JobStopHarness.CreateAsync(root, Ct);
        var jobId = await harness.SubmitUploadAsync(Ct);
        var worker = harness.Worker();
        await worker.StartAsync(Ct);
        await harness.Packager.Started.WaitAsync(Ct);

        await harness.Get<IJobService>().CancelAsync(jobId, JobStopHarness.Actor, Ct);
        var canceled = await harness.WaitForStateAsync(jobId, JobState.Canceled, Ct);
        await worker.StopAsync(Ct);

        Assert.Null(canceled.AssetVersion);
        Assert.Null(canceled.Error);
        Assert.False(Directory.Exists(harness.StagingDirectory(jobId)));
        Assert.Null((await harness.FindProjectAsync(Ct))!.AssetVersion);
        Assert.Empty(harness.Storage.PublishedVersions(JobStopHarness.ProjectId));
        Assert.Null(harness.Storage.ResolveAssetFile(JobStopHarness.ProjectId, 1, "master.m3u8"));
    }
}
