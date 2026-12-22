namespace dpOnDotnet.Projects;

public interface IProjectStore
{
    Task<Page<Project>> ListAsync(ProjectQuery query, CancellationToken ct);
    Task<Project?> FindAsync(string id, CancellationToken ct);
    Task<Project?> FindByYouTubeIdAsync(string youTubeId, CancellationToken ct);
    Task<bool> IsPubliclyVisibleAsync(string projectId, CancellationToken ct);
    Task<IReadOnlyList<Project>> ListPublicForSitemapAsync(CancellationToken ct);
    Task<Project> CreateAsync(Project project, CancellationToken ct);
    Task<Project> UpdateAsync(Project project, CancellationToken ct);
    Task SetAssetAsync(string id, int assetVersion, double? durationSeconds, int? width, int? height, CancellationToken ct);
    Task SetUploadStatusAsync(string id, string status, CancellationToken ct);
    Task ArchiveAsync(string id, int expectedVersion, CancellationToken ct);
    Task IncrementViewsAsync(string id, CancellationToken ct);
}

public interface ICategoryStore
{
    Task<IReadOnlyList<Category>> ListAsync(bool includeHidden, CancellationToken ct);
    Task<Category?> FindAsync(string id, CancellationToken ct);
    Task<Category> CreateAsync(Category category, CancellationToken ct);
    Task<Category> UpdateAsync(Category category, CancellationToken ct);
    Task ReorderAsync(IReadOnlyList<string> orderedIds, CancellationToken ct);
    Task DeleteAsync(string id, int expectedVersion, CancellationToken ct);
}
