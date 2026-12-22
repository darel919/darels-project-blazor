using Xunit;

namespace dpOnDotnet.Tests;

public sealed class SiteFixture : IAsyncLifetime
{
    private SiteHost? host;

    public SiteHost Host => host ?? throw new InvalidOperationException("The site fixture has not been initialized.");

    public async ValueTask InitializeAsync()
    {
        var root = await SiteSeed.CreateRootAsync(CancellationToken.None);
        host = await SiteHost.StartAsync(root, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
        }
    }
}
