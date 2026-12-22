using System.Net;
using System.Text.Json;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class SiteReadinessTests
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Readiness_reports_unavailable_once_the_media_sentinel_is_removed()
    {
        var root = await SiteSeed.CreateRootAsync(Ct);
        await using var site = await SiteHost.StartAsync(root, Ct);
        using var ready = await site.WaitForStatusAsync("/health/ready", HttpStatusCode.OK, Ct);
        Assert.Equal("ready", JsonDocument.Parse(await ready.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("status").GetString());

        File.Delete(Path.Combine(root, "media", SiteSeed.SentinelName));

        using var unavailable = await site.WaitForStatusAsync("/health/ready", HttpStatusCode.ServiceUnavailable, Ct);
        var report = JsonDocument.Parse(await unavailable.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal("unavailable", report.GetProperty("status").GetString());
        Assert.Equal("ok", report.GetProperty("database").GetString());
        Assert.Equal("failed", report.GetProperty("storage").GetString());
    }

    [Fact]
    public async Task YouTube_video_without_a_stored_thumbnail_uses_the_YouTube_one()
    {
        var root = await SiteSeed.CreateRootAsync(Ct);
        File.Delete(Path.Combine(root, "media", "dpThumbnails", SiteSeed.PublicId + ".jpg"));
        await using var site = await SiteHost.StartAsync(root, Ct);
        using var response = await site.WaitForStatusAsync("/watch?v=" + SiteSeed.PublicId, HttpStatusCode.OK, Ct);
        var html = await response.Content.ReadAsStringAsync(Ct);
        var expected = $"https://i.ytimg.com/vi/{SiteSeed.YouTubeId}/hqdefault.jpg";

        Assert.Equal(expected, HtmlText.Meta(html, "property", "og:image"));
        Assert.Equal(expected, HtmlText.JsonLd(html).GetProperty("thumbnailUrl")[0].GetString());
    }

    [Fact]
    public async Task Https_public_origin_marks_its_host_secure_and_ignores_a_blank_proxy_entry()
    {
        var root = await SiteSeed.CreateRootAsync(Ct);
        await using var site = await SiteHost.StartAsync(
            root, Ct, ("PublicOrigin", "https://projects.test"), ("Proxy__KnownNetworks__0", ""));
        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, site.Origin + "/health/live");
        request.Headers.Host = "projects.test";

        using var publicHost = await client.SendAsync(request, Ct);
        using var directAddress = await site.GetAsync("/health/live", Ct);

        Assert.True(publicHost.Headers.Contains("Strict-Transport-Security"));
        Assert.False(directAddress.Headers.Contains("Strict-Transport-Security"));
    }
}
