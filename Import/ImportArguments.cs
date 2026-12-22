namespace dpOnDotnet.Import;

public sealed record ImportArguments(string ProjectsPath, string CategoriesPath, string? MediaRoot, bool DryRun, string? ReportPath, bool UpdateUnedited)
{
    private const string ProjectsOption = "--projects";
    private const string CategoriesOption = "--categories";
    private const string MediaRootOption = "--media-root";
    private const string ReportOption = "--report";
    private const string DryRunFlag = "--dry-run";
    private const string UpdateUneditedFlag = "--update-unedited";

    public static ImportArguments Parse(IReadOnlyList<string> args)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var flags = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < args.Count; index++)
        {
            var name = args[index];
            if (name is DryRunFlag or UpdateUneditedFlag)
            {
                flags.Add(name);
            }
            else if (name is ProjectsOption or CategoriesOption or MediaRootOption or ReportOption)
            {
                index++;
                values[name] = index < args.Count ? args[index] : throw new ArgumentException($"{name} needs a value.");
            }
            else
            {
                throw new ArgumentException($"Unknown option {name}.");
            }
        }

        if (!values.TryGetValue(ProjectsOption, out var projects) || !values.TryGetValue(CategoriesOption, out var categories))
        {
            throw new ArgumentException($"{ProjectsOption} and {CategoriesOption} are required.");
        }

        return new ImportArguments(
            projects,
            categories,
            values.GetValueOrDefault(MediaRootOption),
            flags.Contains(DryRunFlag),
            values.GetValueOrDefault(ReportOption),
            flags.Contains(UpdateUneditedFlag));
    }

    public static string Usage =>
        "Usage: import --projects <json> --categories <json> [--media-root <dir>] [--dry-run] [--report <file>] [--update-unedited]";
}
