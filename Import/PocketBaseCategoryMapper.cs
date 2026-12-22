using System.Text.Json.Nodes;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Import;

internal static class PocketBaseCategoryMapper
{
    private static readonly IReadOnlySet<string> KnownFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "title", "desc", "isHidden", "isExclusive", "created", "updated",
    };

    public static ImportedCategory Map(JsonNode? node, int sortOrder)
    {
        var record = PocketBaseFields.AsRecord(node);
        var extras = PocketBaseFields.Describe(PocketBaseFields.Unmapped(record, KnownFields));
        var category = new Category
        {
            Id = PocketBaseFields.RequiredId(record),
            Title = PocketBaseFields.RequiredText(record, "title"),
            Description = PocketBaseFields.OptionalText(record, "desc", string.Empty),
            IsHidden = PocketBaseFields.OptionalBool(record, "isHidden", false),
            IsExclusive = PocketBaseFields.OptionalBool(record, "isExclusive", false),
            SortOrder = sortOrder,
            CreatedAt = PocketBaseFields.RequiredTime(record, "created"),
            UpdatedAt = PocketBaseFields.RequiredTime(record, "updated"),
            ExtraJson = extras.Json,
        };
        return new ImportedCategory(category, extras.Names);
    }
}
