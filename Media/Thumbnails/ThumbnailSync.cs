using dpOnDotnet.Projects;

namespace dpOnDotnet.Media.Thumbnails;

internal sealed class ThumbnailSync(
    IMediaFiles files, IMediaStorage storage, IProjectStore projects, TimeProvider clock, ILogger<ThumbnailSync> logger)
    : BackgroundService
{
    private const int ParallelCopies = 4;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (files.WorkIsOnTheStore)
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            await TrySyncAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task TrySyncAsync(CancellationToken ct)
    {
        try
        {
            var visible = await projects.ListPublicForSitemapAsync(ct);
            var options = new ParallelOptions { MaxDegreeOfParallelism = ParallelCopies, CancellationToken = ct };
            await Parallel.ForEachAsync(visible, options, (project, _) =>
            {
                storage.RefreshThumbnail(project.Id);
                return ValueTask.CompletedTask;
            });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Thumbnails could not be copied from the media share. The next run retries.");
        }
    }
}
