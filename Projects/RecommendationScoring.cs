using System.Text.RegularExpressions;

namespace dpOnDotnet.Projects;

internal static partial class RecommendationScoring
{
    private const int SameCategoryPoints = 10;

    public static int Total(Project current, Project candidate) =>
        CategoryScore(current, candidate) + TimeScore(current, candidate) + TitleScore(current, candidate);

    public static bool SameCategory(Project current, Project candidate) =>
        PrimaryCategory(current) is { } categoryId && categoryId == PrimaryCategory(candidate);

    public static string? PrimaryCategory(Project project) =>
        project.CategoryIds.Count > 0 ? project.CategoryIds[0] : null;

    public static int TimeScore(Project current, Project candidate)
    {
        var hours = Math.Abs((current.CreatedAt - candidate.CreatedAt).TotalHours);
        return hours switch
        {
            < 24 => 7,
            < 168 => 3,
            < 720 => 1,
            _ => 0,
        };
    }

    public static int TitleScore(Project current, Project candidate)
    {
        var candidateWords = Words(candidate.Title).ToHashSet(StringComparer.Ordinal);
        return Words(current.Title).Distinct(StringComparer.Ordinal).Count(candidateWords.Contains);
    }

    private static int CategoryScore(Project current, Project candidate) =>
        SameCategory(current, candidate) ? SameCategoryPoints : 0;

    private static IEnumerable<string> Words(string title) =>
        NonWordCharacters().Split(title.ToLowerInvariant()).Where(word => word.Length > 0);

    [GeneratedRegex("[^a-z0-9_]+")]
    private static partial Regex NonWordCharacters();
}
