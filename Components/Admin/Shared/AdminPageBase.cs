using Microsoft.AspNetCore.Components;

namespace dpOnDotnet.Components.Admin.Shared;

public abstract class AdminPageBase : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource lifetime = new();

    protected CancellationToken Ct => lifetime.Token;

    public void Dispose()
    {
        lifetime.Cancel();
        lifetime.Dispose();
    }
}
