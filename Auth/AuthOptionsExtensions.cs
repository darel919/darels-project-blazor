namespace dpOnDotnet.Auth;

internal static class AuthOptionsExtensions
{
    public static bool IsConfigured(this AuthOptions options) =>
        !string.IsNullOrWhiteSpace(options.Authority) && !string.IsNullOrWhiteSpace(options.ClientId);
}
