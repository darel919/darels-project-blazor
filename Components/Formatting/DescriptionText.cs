using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.AspNetCore.Components;

namespace dpOnDotnet.Components.Formatting;

public static partial class DescriptionText
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UseAutoLinks()
        .UseSoftlineBreakAsHardlineBreak()
        .Build();

    public static MarkupString Html(string description)
    {
        var document = Markdown.Parse(description, Pipeline);
        RestrictLinks(document);
        var open = new Stack<string>();
        var html = new StringBuilder(EncodedTag().Replace(document.ToHtml(Pipeline), match => Restore(match, open)));
        foreach (var name in open)
        {
            html.Append("</").Append(name).Append('>');
        }

        return new MarkupString(html.ToString());
    }

    public static string Plain(string description) =>
        Tag().Replace(Markdown.ToPlainText(description, Pipeline), string.Empty).Trim();

    private static void RestrictLinks(MarkdownDocument document)
    {
        foreach (var link in document.Descendants<LinkInline>())
        {
            link.IsImage = false;
            link.Title = null;
            link.Url = IsSafeUrl(link.Url) ? link.Url : string.Empty;
            link.GetAttributes().AddProperty("rel", "nofollow ugc noopener");
        }

        foreach (var link in document.Descendants<AutolinkInline>())
        {
            link.Url = link.IsEmail || IsSafeUrl(link.Url) ? link.Url : string.Empty;
            link.GetAttributes().AddProperty("rel", "nofollow ugc noopener");
        }
    }

    private static bool IsSafeUrl(string? url) =>
        url is not null
        && (url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal)
            || Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto");

    private static string Restore(Match match, Stack<string> open)
    {
        var name = match.Groups["name"].Value.ToLowerInvariant();
        var closing = match.Groups["slash"].Length > 0;
        if (name == "br")
        {
            return "<br>";
        }

        if (!closing)
        {
            open.Push(name);
            return $"<{name}>";
        }

        if (open.TryPeek(out var current) && current == name)
        {
            open.Pop();
            return $"</{name}>";
        }

        return match.Value;
    }

    [GeneratedRegex(@"&lt;(?<slash>/?)(?<name>b|strong|i|em|u|br)\s*/?&gt;", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EncodedTag();

    [GeneratedRegex(@"</?(b|strong|i|em|u|br)\s*/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Tag();
}
