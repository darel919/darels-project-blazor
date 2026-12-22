using System.Text.RegularExpressions;

namespace dpOnDotnet.Components.Admin.Jobs;

public static class JobErrorText
{
    private const int MaxLength = 240;

    private static readonly Regex AbsolutePath = new(@"(?<!\w)(?:/|[A-Za-z]:\\)\S+");

    public static string? Sanitize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var firstLine = text.Split('\n', 2)[0].Trim();
        var masked = AbsolutePath.Replace(firstLine, "[path]");
        return masked.Length <= MaxLength ? masked : masked[..MaxLength] + "...";
    }
}
