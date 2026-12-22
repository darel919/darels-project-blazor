using dpOnDotnet.Projects;
using Microsoft.AspNetCore.Routing;

namespace dpOnDotnet.Components;

public static class SearchSuggestEndpoint
{
    private const int MaxSuggestions = 8;
    private const int MaxQueryLength = 128;

    public static IEndpointRouteBuilder MapDarelSuggest(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/search/suggest", SuggestAsync);
        return app;
    }

    private static async Task<IResult> SuggestAsync(string? q, IProjectStore projects, CancellationToken ct)
    {
        var term = q?.Trim() ?? "";
        if (term.Length == 0)
        {
            return Results.Json(Array.Empty<SearchSuggestion>());
        }

        if (term.Length > MaxQueryLength)
        {
            term = term[..MaxQueryLength];
        }

        var page = await projects.ListAsync(
            new ProjectQuery { Search = term, PageSize = MaxSuggestions, IncludeHidden = false },
            ct);
        var suggestions = page.Items
            .Select(project => new SearchSuggestion(project.Id, project.Title))
            .ToArray();
        return Results.Json(suggestions);
    }
}

public sealed record SearchSuggestion(string Id, string Title);
