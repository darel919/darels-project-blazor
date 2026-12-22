using dpOnDotnet.Projects;

namespace dpOnDotnet.Import;

public sealed class RecordRejectedException(string reason) : Exception(reason);

public sealed record ImportedCategory(Category Category, IReadOnlyList<string> UnmappedFields);

public sealed record ImportedProject(Project Project, IReadOnlyList<string> UnmappedFields);
