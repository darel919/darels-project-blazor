using dpOnDotnet.Processing;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Components.Manage.Content;

public enum ContentStatus { All, Public, Hidden, Archived }

public sealed record ContentRow(Project Project, ContentStatus Status, string? JobId, JobState? JobState);

public static class ContentListing
{
    public const int PageSize = 24;
    private const int ScanPageSize = 200;

    public static ContentStatus ParseStatus(string? value) =>
        Enum.TryParse(value, true, out ContentStatus status) && Enum.IsDefined(status) ? status : ContentStatus.All;

    public static ContentStatus StatusOf(Project project, IReadOnlySet<string> hiddenCategories)
    {
        if (project.ArchivedAt is not null)
        {
            return ContentStatus.Archived;
        }

        var isPublic = !project.IsHidden && project.CategoryIds.All(id => !hiddenCategories.Contains(id));
        return isPublic ? ContentStatus.Public : ContentStatus.Hidden;
    }

    public static async Task<Page<ContentRow>> LoadAsync(string? search, ContentStatus status, int pageNumber,
        IProjectStore projects, ICategoryStore categories, IJobStore jobs, CancellationToken ct)
    {
        var hiddenCategories = await HiddenCategoryIdsAsync(categories, ct);
        var page = status == ContentStatus.All
            ? await projects.ListAsync(QueryFor(search, pageNumber, PageSize), ct)
            : await FilterAsync(search, status, pageNumber, projects, hiddenCategories, ct);
        var rows = await Task.WhenAll(page.Items.Select(project => RowAsync(project, hiddenCategories, jobs, ct)));
        return new Page<ContentRow>(rows, page.Total, page.PageNumber, page.PageSize);
    }

    public static async Task<IReadOnlyList<ContentStatus>> StatusCountsAsync(IProjectStore projects, ICategoryStore categories,
        CancellationToken ct)
    {
        var hiddenCategories = await HiddenCategoryIdsAsync(categories, ct);
        var all = await AllAsync(null, projects, ct);
        return all.Select(project => StatusOf(project, hiddenCategories)).ToList();
    }

    public static string JobStateLabel(JobState? state) => state switch
    {
        null => "No job",
        JobState.Uploading => "Upload not finished",
        JobState.Uploaded or JobState.Probing => "Analyzing",
        JobState.AwaitingOptions => "Waiting for choices",
        JobState.Queued => "Queued",
        JobState.Processing => "Processing",
        JobState.Validating => "Validating",
        JobState.Ready => "Ready",
        JobState.Failed => "Failed",
        JobState.CancelRequested => "Cancelling",
        JobState.Canceled => "Canceled",
        _ => "Unknown",
    };

    private static async Task<IReadOnlySet<string>> HiddenCategoryIdsAsync(ICategoryStore categories, CancellationToken ct) =>
        (await categories.ListAsync(true, ct)).Where(category => category.IsHidden).Select(category => category.Id).ToHashSet();

    private static async Task<Page<Project>> FilterAsync(string? search, ContentStatus status, int pageNumber,
        IProjectStore projects, IReadOnlySet<string> hiddenCategories, CancellationToken ct)
    {
        var all = await AllAsync(search, projects, ct);
        var matches = all.Where(project => StatusOf(project, hiddenCategories) == status).ToList();
        var items = matches.Skip((pageNumber - 1) * PageSize).Take(PageSize).ToList();
        return new Page<Project>(items, matches.Count, pageNumber, PageSize);
    }

    private static async Task<IReadOnlyList<Project>> AllAsync(string? search, IProjectStore projects, CancellationToken ct)
    {
        var all = new List<Project>();
        var scanPage = 1;
        Page<Project> batch;
        do
        {
            batch = await projects.ListAsync(QueryFor(search, scanPage, ScanPageSize), ct);
            all.AddRange(batch.Items);
            scanPage++;
        } while (scanPage <= batch.PageCount);

        return all;
    }

    private static async Task<ContentRow> RowAsync(Project project, IReadOnlySet<string> hiddenCategories, IJobStore jobs, CancellationToken ct)
    {
        var latest = (await jobs.ListForProjectAsync(project.Id, ct)).MaxBy(job => job.CreatedAt);
        return new ContentRow(project, StatusOf(project, hiddenCategories), latest?.Id, latest?.State);
    }

    private static ProjectQuery QueryFor(string? search, int pageNumber, int pageSize) => new()
    {
        PageNumber = pageNumber,
        PageSize = pageSize,
        IncludeHidden = true,
        Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
    };
}
