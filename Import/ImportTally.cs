namespace dpOnDotnet.Import;

internal sealed class EntityTally
{
    public int Source { get; set; }
    public int Imported { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public int Rejected { get; set; }

    public EntityCounts ToCounts() => new(Source, Imported, Updated, Skipped, Rejected);
}

internal sealed class ImportTally
{
    public EntityTally Projects { get; } = new();

    public EntityTally Categories { get; } = new();

    public int LinksWritten { get; set; }

    public int DuplicateYouTubeIds { get; set; }

    public List<MissingCategoryReference> MissingCategoryReferences { get; } = [];

    public List<string> DuplicateProjectIds { get; } = [];

    public List<string> DuplicateCategoryIds { get; } = [];

    public List<RejectedRecord> Rejected { get; } = [];

    public Dictionary<string, int> UnmappedFields { get; } = new(StringComparer.Ordinal);

    public void Reject(EntityTally tally, string record, string reason)
    {
        tally.Rejected++;
        Rejected.Add(new RejectedRecord(record, reason));
    }

    public void CountUnmapped(IEnumerable<string> fieldNames)
    {
        foreach (var name in fieldNames)
        {
            UnmappedFields[name] = UnmappedFields.GetValueOrDefault(name) + 1;
        }
    }
}
