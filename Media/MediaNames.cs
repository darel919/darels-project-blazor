using System.Diagnostics.CodeAnalysis;

namespace dpOnDotnet.Media;

internal sealed record LegacyFile(string FileName, string ProjectId);

internal static class MediaNames
{
    private const int MaxIdLength = 64;
    private const int MaxSegmentLength = 255;
    private const int GuidLength = 36;
    private static readonly string[] LegacyExtensions = [".m3u8", ".ts", ".vtt", ".m4s", ".mp4"];

    public const string UploadTempSuffix = ".part";

    public static bool IsSafeId([NotNullWhen(true)] string? value) =>
        value is { Length: >= 1 and <= MaxIdLength } && value.All(IsIdCharacter);

    public static bool IsSafeExtension(string extension) =>
        extension.Length == 0
        || (extension is { Length: >= 2 and <= 9 } && extension[0] == '.' && extension.Skip(1).All(char.IsAsciiLetterOrDigit));

    public static bool IsSafeRelativePath([NotNullWhen(true)] string? path) =>
        !string.IsNullOrEmpty(path) && path.Split('/').All(IsSafeSegment);

    public static bool IsSafeSegment(string segment) =>
        segment is { Length: >= 1 and <= MaxSegmentLength } && segment[0] != '.' && segment.All(IsSegmentCharacter);

    public static LegacyFile? ParseLegacy(string requested)
    {
        if (requested.Length == GuidLength && IsGuidPrefix(requested))
        {
            return new LegacyFile($"{requested}_master.m3u8", requested);
        }

        return IsLegacyFileName(requested) ? new LegacyFile(requested, requested[..GuidLength]) : null;
    }

    private static bool IsLegacyFileName(string name) =>
        name.Length > GuidLength + 1
        && name[GuidLength] == '_'
        && IsGuidPrefix(name)
        && IsSafeSegment(name)
        && LegacyExtensions.Any(extension => name.EndsWith(extension, StringComparison.Ordinal));

    private static bool IsGuidPrefix(string value) =>
        value.Length >= GuidLength && Guid.TryParseExact(value.AsSpan(0, GuidLength), "D", out _);

    private static bool IsIdCharacter(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is '_' or '-';

    private static bool IsSegmentCharacter(char character) =>
        IsIdCharacter(character) || character == '.';
}
