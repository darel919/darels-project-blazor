using System.Text.Json.Nodes;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Import;

internal static class PocketBaseProjectMapper
{
    private const string UploadStatusField = "upload_status";
    private const string ProgressField = "progress";

    private static readonly IReadOnlySet<string> KnownFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "title", "desc", "creator", "category", "created", "updated", "isHidden", "source",
        "total_views", "upload_status", "yt_data", "yt_vid_id",
    };

    public static ImportedProject Map(JsonNode? node)
    {
        var record = PocketBaseFields.AsRecord(node);
        var extra = PocketBaseFields.Unmapped(record, KnownFields);
        var uploadStatus = UploadStatus(record, extra);
        var extras = PocketBaseFields.Describe(extra);
        var project = new Project
        {
            Id = PocketBaseFields.RequiredId(record),
            Title = PocketBaseFields.RequiredText(record, "title"),
            Description = PocketBaseFields.OptionalText(record, "desc", string.Empty),
            Creator = PocketBaseFields.OptionalText(record, "creator", string.Empty),
            Source = Source(record),
            YouTubeId = YouTubeId(record),
            YouTubeJson = YouTubeJson(record),
            IsHidden = PocketBaseFields.OptionalBool(record, "isHidden", false),
            TotalViews = PocketBaseFields.OptionalCount(record, "total_views"),
            UploadStatus = uploadStatus,
            CreatedAt = PocketBaseFields.RequiredTime(record, "created"),
            UpdatedAt = PocketBaseFields.RequiredTime(record, "updated"),
            ExtraJson = extras.Json,
            CategoryIds = PocketBaseFields.TextList(record, "category"),
        };
        return new ImportedProject(project, extras.Names);
    }

    private static string UploadStatus(JsonObject record, JsonObject extra)
    {
        if (!record.TryGetPropertyValue(UploadStatusField, out var node) || node is not JsonObject status)
        {
            throw PocketBaseFields.Reject(UploadStatusField, "must be an object");
        }

        if (status.ContainsKey(ProgressField))
        {
            extra[UploadStatusField] = status.DeepClone();
        }

        return PocketBaseFields.RequiredText(status, "status");
    }

    private static string Source(JsonObject record)
    {
        var source = PocketBaseFields.RequiredText(record, "source");
        return source is ProjectSources.YouTube or ProjectSources.SelfHosted
            ? source
            : throw PocketBaseFields.Reject("source", "must be youtube or selfhost");
    }

    private static string? YouTubeId(JsonObject record)
    {
        var id = PocketBaseFields.OptionalText(record, "yt_vid_id", string.Empty);
        return string.IsNullOrWhiteSpace(id) ? null : id;
    }

    private static string? YouTubeJson(JsonObject record)
    {
        if (!record.TryGetPropertyValue("yt_data", out var node) || node is null)
        {
            return null;
        }

        return node is JsonObject data
            ? data.ToJsonString()
            : throw PocketBaseFields.Reject("yt_data", "must be an object or null");
    }
}
