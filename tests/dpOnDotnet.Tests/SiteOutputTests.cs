using System.Net;
using System.Xml.Linq;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class SiteOutputTests(SiteFixture fixture) : IClassFixture<SiteFixture>
{
    private static readonly XNamespace SitemapNs = "http://www.sitemaps.org/schemas/sitemap/0.9";
    private static readonly XNamespace VideoNs = "http://www.google.com/schemas/sitemap-video/1.1";

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private SiteHost Site => fixture.Host;

    [Fact]
    public async Task Public_watch_page_escapes_the_title_and_publishes_video_metadata()
    {
        using var response = await Site.GetAsync("/watch?v=" + SiteSeed.PublicId, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(Ct);
        Assert.Equal(SiteSeed.PublicTitle + " · darel's Projects", HtmlText.Title(html));
        Assert.Equal(SiteSeed.PublicTitle + " · darel's Projects", HtmlText.Meta(html, "property", "og:title"));
        Assert.Equal(SiteSeed.PublicDescription, HtmlText.Meta(html, "name", "description"));
        Assert.Equal(SiteSeed.PublicDescription, HtmlText.Meta(html, "property", "og:description"));
        Assert.Equal("index,follow", HtmlText.Meta(html, "name", "robots"));
        Assert.Equal("video.other", HtmlText.Meta(html, "property", "og:type"));
        Assert.Equal(WatchUrl, HtmlText.Canonical(html));
        Assert.Equal(WatchUrl, HtmlText.Meta(html, "property", "og:url"));
        Assert.Equal(Site.Origin + "/thumb?id=" + SiteSeed.PublicId, HtmlText.Meta(html, "property", "og:image"));
        Assert.Contains("&quot;Night&quot;", html, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;bold&lt;/b&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>bold</b>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Public_watch_page_embeds_a_video_object_json_ld_block()
    {
        using var response = await Site.GetAsync("/watch?v=" + SiteSeed.PublicId, Ct);

        var jsonLd = HtmlText.JsonLd(await response.Content.ReadAsStringAsync(Ct));

        Assert.Equal("https://schema.org", jsonLd.GetProperty("@context").GetString());
        Assert.Equal("VideoObject", jsonLd.GetProperty("@type").GetString());
        Assert.Equal(SiteSeed.PublicTitle, jsonLd.GetProperty("name").GetString());
        Assert.Equal(SiteSeed.PublicDescription, jsonLd.GetProperty("description").GetString());
        Assert.Equal(WatchUrl, jsonLd.GetProperty("url").GetString());
        Assert.Equal("PT42S", jsonLd.GetProperty("duration").GetString());
        Assert.Equal("https://www.youtube-nocookie.com/embed/" + SiteSeed.YouTubeId,
            jsonLd.GetProperty("embedUrl").GetString());
        var thumbnails = jsonLd.GetProperty("thumbnailUrl").EnumerateArray().Select(item => item.GetString()).ToArray();
        Assert.Equal([Site.Origin + "/thumb?id=" + SiteSeed.PublicId], thumbnails);
    }

    [Fact]
    public async Task Hidden_watch_page_is_not_found_and_does_not_leak_the_title()
    {
        using var response = await Site.GetAsync("/watch?v=" + SiteSeed.HiddenId, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain(SiteSeed.HiddenTitle, html, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden description", html, StringComparison.Ordinal);
        Assert.Equal("noindex,nofollow", HtmlText.Meta(html, "name", "robots"));
    }

    [Fact]
    public async Task Sitemap_is_well_formed_xml_and_lists_only_public_projects()
    {
        using var response = await Site.GetAsync("/sitemap.xml", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/xml", response.Content.Headers.ContentType?.MediaType);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var document = XDocument.Parse(text);
        var locations = document.Descendants(SitemapNs + "loc").Select(element => element.Value).ToArray();
        Assert.Contains(WatchUrl, locations);
        Assert.Contains(Site.Origin + "/category?id=" + SiteSeed.CategoryId, locations);
        Assert.DoesNotContain(locations, location => location.Contains(SiteSeed.HiddenId, StringComparison.Ordinal));
        Assert.DoesNotContain(SiteSeed.HiddenTitle, text, StringComparison.Ordinal);
        var video = document.Descendants(VideoNs + "title").Single();
        Assert.Equal(SiteSeed.PublicTitle, video.Value);
    }

    [Fact]
    public async Task Robots_txt_disallows_private_areas_and_points_to_the_sitemap()
    {
        using var response = await Site.GetAsync("/robots.txt", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        var lines = (await response.Content.ReadAsStringAsync(Ct)).Split('\n');
        Assert.Contains("User-agent: *", lines);
        Assert.Contains("Disallow: /manage", lines);
        Assert.Contains("Disallow: /admin", lines);
        Assert.Contains("Sitemap: " + Site.Origin + "/sitemap.xml", lines);
    }

    private string WatchUrl => Site.Origin + "/watch?v=" + SiteSeed.PublicId;
}
