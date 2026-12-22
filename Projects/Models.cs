namespace dpOnDotnet.Projects;

public static class ProjectSources
{
    public const string SelfHosted = "selfhost";
    public const string YouTube = "youtube";
}

public sealed record Project
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string Description { get; init; } = "";
    public string Creator { get; init; } = "";
    public string Source { get; init; } = ProjectSources.SelfHosted;
    public string? YouTubeId { get; init; }
    public string? YouTubeJson { get; init; }
    public bool IsHidden { get; init; }
    public long TotalViews { get; init; }
    public string UploadStatus { get; init; } = "done";
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public string? ExtraJson { get; init; }
    public int Version { get; init; } = 1;
    public int? AssetVersion { get; init; }
    public double? DurationSeconds { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
    public DateTimeOffset? ArchivedAt { get; init; }
    public IReadOnlyList<string> CategoryIds { get; init; } = [];
}

public sealed record Category
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string Description { get; init; } = "";
    public bool IsHidden { get; init; }
    public bool IsExclusive { get; init; }
    public int SortOrder { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public string? ExtraJson { get; init; }
    public int Version { get; init; } = 1;
}

public sealed record Page<T>(IReadOnlyList<T> Items, int Total, int PageNumber, int PageSize)
{
    public int PageCount => Total == 0 ? 1 : (int)Math.Ceiling(Total / (double)PageSize);
}

public enum ProjectSort { Newest, Oldest }

public sealed record ProjectQuery
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 24;
    public ProjectSort Sort { get; init; } = ProjectSort.Newest;
    public string? CategoryId { get; init; }
    public string? Search { get; init; }
    public bool IncludeHidden { get; init; }
}

public sealed record Recommendations(Category? Category, IReadOnlyList<Project> SameCategory, IReadOnlyList<Project> Others);

public sealed class ConflictException(string message) : Exception(message);
