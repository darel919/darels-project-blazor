using dpOnDotnet.Projects;

namespace dpOnDotnet.Components.Manage.Content;

public sealed record ContentSummary(int Total, int Public, int Hidden, int Archived)
{
    public static async Task<ContentSummary> LoadAsync(IProjectStore projects, ICategoryStore categories, CancellationToken ct)
    {
        var all = await ContentListing.StatusCountsAsync(projects, categories, ct);
        return new ContentSummary(all.Count, Count(all, ContentStatus.Public), Count(all, ContentStatus.Hidden),
            Count(all, ContentStatus.Archived));
    }

    private static int Count(IReadOnlyList<ContentStatus> statuses, ContentStatus wanted) =>
        statuses.Count(status => status == wanted);
}
