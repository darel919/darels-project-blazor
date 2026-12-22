using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace dpOnDotnet.Tests;

internal static partial class HtmlText
{
    public static string Title(string html) => Decoded(Capture(TitlePattern(), html, "title"));

    public static string Meta(string html, string attribute, string key)
    {
        var pattern = new Regex($"<meta\\s+{attribute}=\"{Regex.Escape(key)}\"\\s+content=\"([^\"]*)\"", RegexOptions.CultureInvariant);
        return Decoded(Capture(pattern, html, $"meta {key}"));
    }

    public static string Canonical(string html)
    {
        var pattern = new Regex("<link\\s+rel=\"canonical\"\\s+href=\"([^\"]*)\"", RegexOptions.CultureInvariant);
        return Decoded(Capture(pattern, html, "canonical link"));
    }

    public static JsonElement JsonLd(string html)
    {
        var json = Capture(JsonLdPattern(), html, "application/ld+json script");
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    [GeneratedRegex("<title>(.*?)</title>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex TitlePattern();

    [GeneratedRegex("<script type=\"application/ld[^\"]*json\">(.*?)</script>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex JsonLdPattern();

    private static string Capture(Regex pattern, string html, string what)
    {
        var match = pattern.Match(html);
        Assert.True(match.Success, $"The page has no {what}.");
        return match.Groups[1].Value;
    }

    private static string Decoded(string value) => WebUtility.HtmlDecode(value);
}
