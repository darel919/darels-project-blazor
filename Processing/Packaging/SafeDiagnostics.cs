namespace dpOnDotnet.Processing.Packaging;

internal static class SafeDiagnostics
{
    private const int MaxLength = 240;

    public static string Summarize(string errorTail, IEnumerable<string?> sensitivePaths)
    {
        var lines = errorTail.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var line = lines.LastOrDefault(text => text.Contains("error", StringComparison.OrdinalIgnoreCase))
            ?? lines.LastOrDefault()
            ?? "no diagnostic output";
        foreach (var path in sensitivePaths)
        {
            if (!string.IsNullOrEmpty(path))
            {
                line = line.Replace(path, "[path]", StringComparison.Ordinal);
            }
        }

        return line.Length <= MaxLength ? line : line[..MaxLength];
    }
}
