using System.Diagnostics.CodeAnalysis;

namespace dpOnDotnet.Auth;

internal static class LocalReturnUrl
{
    public static string Resolve(string? returnUrl) =>
        IsLocal(returnUrl) ? returnUrl : AuthConstants.HomePath;

    private static bool IsLocal([NotNullWhen(true)] string? url) =>
        url is { Length: > 1 } && url[0] == '/' && url[1] is not ('/' or '\\') && url.All(IsAllowedCharacter);

    private static bool IsAllowedCharacter(char character) =>
        character != '\\' && !char.IsControl(character);
}
