using System.Text.RegularExpressions;
using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Components.Admin.Audit;

public sealed partial class AuditNames
{
    private const string Unknown = "Removed item";
    private readonly Dictionary<string, string> names;

    private AuditNames(Dictionary<string, string> names) => this.names = names;

    public string Readable(string? text) =>
        text is null ? string.Empty : Identifier().Replace(text, match => names.GetValueOrDefault(match.Value, Unknown));

    public static async Task<AuditNames> LoadAsync(IReadOnlyList<AuditEntry> entries, IProjectStore projects,
        ICategoryStore categories, IJobStore jobs, CancellationToken ct)
    {
        var names = (await categories.ListAsync(true, ct)).ToDictionary(category => category.Id, category => category.Title);
        var identifiers = entries.SelectMany(entry => Identifier().Matches($"{entry.Target} {entry.Detail}"))
            .Select(match => match.Value)
            .Distinct()
            .Where(id => !names.ContainsKey(id));
        foreach (var id in identifiers)
        {
            var name = (await jobs.FindAsync(id, ct))?.FileName ?? (await projects.FindAsync(id, ct))?.Title;
            if (name is not null)
            {
                names[id] = name;
            }
        }

        return new AuditNames(names);
    }

    [GeneratedRegex(@"\b([0-9a-f]{32}|(?=[a-z]*[0-9])[a-z0-9]{15})\b")]
    private static partial Regex Identifier();
}
