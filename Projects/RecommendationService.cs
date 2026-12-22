namespace dpOnDotnet.Projects;

public sealed class RecommendationService(IProjectStore projects, ICategoryStore categories)
{
    private const int ListLimit = 15;
    private const int TopRelevantCount = 8;
    private const int CandidateLimit = 100;

    public async Task<Recommendations?> ForAsync(string projectId, bool includeHidden, CancellationToken ct)
    {
        var current = await projects.FindAsync(projectId, ct);
        if (current is null || !await IsVisibleAsync(current, includeHidden, ct))
        {
            return null;
        }

        var category = await FindPrimaryCategoryAsync(current, ct);
        var sameCategory = SameCategory(current, await SameCategoryCandidatesAsync(current, includeHidden, ct));
        IReadOnlyList<Project> others = category?.IsExclusive == true
            ? []
            : Others(current, await RecentCandidatesAsync(current, includeHidden, ct));
        return new Recommendations(category, sameCategory, others);
    }

    private async Task<bool> IsVisibleAsync(Project current, bool includeHidden, CancellationToken ct) =>
        includeHidden ? current.ArchivedAt is null : await projects.IsPubliclyVisibleAsync(current.Id, ct);

    private async Task<Category?> FindPrimaryCategoryAsync(Project current, CancellationToken ct) =>
        RecommendationScoring.PrimaryCategory(current) is { } categoryId
            ? await categories.FindAsync(categoryId, ct)
            : null;

    private async Task<List<Project>> SameCategoryCandidatesAsync(Project current, bool includeHidden, CancellationToken ct)
    {
        if (RecommendationScoring.PrimaryCategory(current) is not { } categoryId)
        {
            return [];
        }

        var query = new ProjectQuery { CategoryId = categoryId, PageSize = CandidateLimit, IncludeHidden = includeHidden };
        return await CandidatesAsync(current.Id, query, ct);
    }

    private Task<List<Project>> RecentCandidatesAsync(Project current, bool includeHidden, CancellationToken ct) =>
        CandidatesAsync(current.Id, new ProjectQuery { PageSize = CandidateLimit, IncludeHidden = includeHidden }, ct);

    private async Task<List<Project>> CandidatesAsync(string projectId, ProjectQuery query, CancellationToken ct) =>
        (await projects.ListAsync(query, ct)).Items.Where(project => project.Id != projectId).ToList();

    private static IReadOnlyList<Project> SameCategory(Project current, IReadOnlyList<Project> candidates) =>
        candidates
            .Where(candidate => RecommendationScoring.SameCategory(current, candidate))
            .OrderByDescending(candidate => RecommendationScoring.TimeScore(current, candidate))
            .ThenByDescending(candidate => RecommendationScoring.TitleScore(current, candidate))
            .Take(ListLimit)
            .ToList();

    private static IReadOnlyList<Project> Others(Project current, IReadOnlyList<Project> candidates)
    {
        var scored = candidates
            .Select(candidate => (Project: candidate, Score: RecommendationScoring.Total(current, candidate)))
            .ToList();
        var relevant = scored
            .Where(entry => entry.Score > 0)
            .OrderByDescending(entry => entry.Score)
            .Select(entry => entry.Project)
            .ToList();
        var topCount = Math.Min(TopRelevantCount, relevant.Count);
        var top = relevant.Take(topCount).ToArray();
        Random.Shared.Shuffle(top);

        var unscored = scored
            .Where(entry => entry.Score == 0)
            .Select(entry => entry.Project)
            .ToArray();
        Random.Shared.Shuffle(unscored);

        return top.Concat(relevant.Skip(topCount)).Concat(unscored).Take(ListLimit).ToList();
    }
}
