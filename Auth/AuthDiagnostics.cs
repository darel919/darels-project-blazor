using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace dpOnDotnet.Auth;

internal static class AuthDiagnostics
{
    private const string Category = "dpOnDotnet.Auth";

    public static ILogger For(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(Category);

    public static bool IsProviderUnreachable(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is HttpRequestException or TimeoutException or TaskCanceledException)
            {
                return true;
            }
        }

        return false;
    }
}
