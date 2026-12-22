namespace dpOnDotnet.Import;

public sealed record EntityCounts(int Source, int Imported, int Updated, int Skipped, int Rejected);

public sealed record RejectedRecord(string Record, string Reason);

public sealed record MissingCategoryReference(string ProjectId, string CategoryId);

public sealed record MediaReport(IReadOnlyList<string> MissingMaster, IReadOnlyList<string> MissingThumbnail);

public sealed record ImportReport(
    bool DryRun,
    bool Committed,
    EntityCounts Projects,
    EntityCounts Categories,
    int LinksWritten,
    IReadOnlyList<MissingCategoryReference> MissingCategoryReferences,
    IReadOnlyList<string> DuplicateProjectIds,
    IReadOnlyList<string> DuplicateCategoryIds,
    int DuplicateYouTubeIds,
    IReadOnlyDictionary<string, int> UnmappedFields,
    IReadOnlyList<RejectedRecord> Rejected,
    MediaReport? Media)
{
    public int ExitCode => Rejected.Count > 0 ? 1 : 0;
}
