using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using dpOnDotnet.Processing;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Jobs;

public static partial class UploadRules
{
    private static readonly HashSet<string> VideoContainers = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".m4v", ".mov", ".mkv", ".webm", ".avi", ".wmv", ".flv", ".mpeg", ".mpg", ".ts", ".m2ts",
    };

    public static NewUpload ValidateAndNormalize(NewUpload upload, EncodingSettings settings)
    {
        var title = Required(upload.Title, "Title", JobLimits.MaxTitleLength);
        var categoryId = Optional(upload.CategoryId, "Category", 64);
        var creator = Optional(upload.Creator, "Creator", JobLimits.MaxCreatorLength);
        var description = Optional(upload.Description, "Description", JobLimits.MaxDescriptionLength);
        ValidateSize(upload.Size, settings);
        return upload with
        {
            Title = title,
            CategoryId = categoryId,
            Creator = creator,
            Description = description,
            RecordedAt = RecordDate(upload.RecordedAt),
            FileName = SanitizeFileName(upload.FileName),
        };
    }

    public static UploadDetails NormalizeDetails(UploadDetails details) =>
        new(Required(details.Title, "Title", JobLimits.MaxTitleLength),
            Optional(details.Description, "Description", JobLimits.MaxDescriptionLength),
            Required(details.CategoryId, "Category", 64),
            Optional(details.Creator, "Creator", JobLimits.MaxCreatorLength),
            RecordDate(details.RecordedAt));

    public static DateTimeOffset RecordDate(DateTimeOffset recordedAt) => new(recordedAt.Date, TimeSpan.Zero);

    public static string ExtensionOf(string sanitizedFileName) => Path.GetExtension(sanitizedFileName).ToLowerInvariant();

    public static void ValidateSize(long size, EncodingSettings settings)
    {
        if (size <= 0)
        {
            throw new ValidationException("The file is empty.");
        }

        if (size > settings.MaxUploadBytes)
        {
            throw new ValidationException($"The file is larger than the {FormatMegabytes(settings.MaxUploadBytes)} upload limit.");
        }
    }

    public static string SanitizeFileName(string? fileName)
    {
        var name = Path.GetFileName((fileName ?? "").Replace('\\', '/').Trim());
        name = InvalidNameCharacters().Replace(name, "_").Trim(' ', '.');
        if (name.Length == 0)
        {
            throw new ValidationException("A file name is required.");
        }

        var extension = Path.GetExtension(name);
        if (!VideoContainers.Contains(extension))
        {
            throw new ValidationException("Unsupported file type. Use MP4, M4V, MOV, MKV, WebM, AVI, WMV, FLV, MPEG, TS, or M2TS.");
        }

        var baseName = Path.GetFileNameWithoutExtension(name);
        var maxBase = JobLimits.MaxFileNameLength - extension.Length;
        if (baseName.Length > maxBase)
        {
            baseName = baseName[..maxBase];
        }

        return baseName.Length == 0 ? "upload" + extension.ToLowerInvariant() : baseName + extension.ToLowerInvariant();
    }

    private static string Required(string? value, string label, int maxLength)
    {
        var trimmed = (value ?? "").Trim();
        if (trimmed.Length == 0)
        {
            throw new ValidationException($"{label} is required.");
        }

        return Within(trimmed, label, maxLength);
    }

    private static string Optional(string? value, string label, int maxLength) =>
        Within((value ?? "").Trim(), label, maxLength);

    private static string Within(string value, string label, int maxLength) =>
        value.Length <= maxLength
            ? value
            : throw new ValidationException($"{label} must be {maxLength} characters or fewer.");

    private static string FormatMegabytes(long bytes) => $"{bytes / (1024.0 * 1024 * 1024):0.##} GB";

    [GeneratedRegex("[\\x00-\\x1F<>:\"|?*]")]
    private static partial Regex InvalidNameCharacters();
}
