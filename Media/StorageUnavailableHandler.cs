using Microsoft.AspNetCore.Diagnostics;

namespace dpOnDotnet.Media;

internal sealed class StorageUnavailableHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not StorageUnavailableException)
        {
            return false;
        }

        await ServiceUnavailableResult.Create(context).ExecuteAsync(context);
        return true;
    }
}
