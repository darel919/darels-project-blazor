using dpOnDotnet.Projects;

namespace dpOnDotnet.Components.Manage.Categories;

public static class CategoryArrangement
{
    public static bool IsDuplicateTitle(IEnumerable<Category> categories, string title, string? ignoredId) =>
        categories.Any(category => category.Id != ignoredId && string.Equals(category.Title, title, StringComparison.OrdinalIgnoreCase));

    public static int NextSortOrder(IReadOnlyList<Category> categories) =>
        categories.Count == 0 ? 0 : categories.Max(category => category.SortOrder) + 1;

    public static bool TryParseCommand(string? command, out int offset, out string categoryId)
    {
        var parts = (command ?? "").Split(':', 2);
        offset = parts[0] switch
        {
            "up" => -1,
            "down" => 1,
            _ => 0,
        };
        categoryId = parts.Length == 2 ? parts[1] : "";
        return offset != 0 && categoryId.Length > 0;
    }

    public static async Task<bool> MoveAsync(ICategoryStore store, string categoryId, int offset, CancellationToken ct)
    {
        var ordered = (await store.ListAsync(true, ct)).Select(category => category.Id).ToList();
        var index = ordered.IndexOf(categoryId);
        var target = index + offset;
        if (index < 0 || target < 0 || target >= ordered.Count)
        {
            return false;
        }

        (ordered[index], ordered[target]) = (ordered[target], ordered[index]);
        await store.ReorderAsync(ordered, ct);
        return true;
    }
}
