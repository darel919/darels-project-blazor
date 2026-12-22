using System.ComponentModel.DataAnnotations;
using System.Globalization;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Components.Manage.Content;

public sealed class ContentEditModel : IValidatableObject
{
    private const string DateFormat = "yyyy-MM-dd";

    public int Version { get; set; }

    [Required(ErrorMessage = "Enter a title.")]
    [StringLength(200, ErrorMessage = "Keep the title under 200 characters.")]
    public string Title { get; set; } = "";

    [StringLength(5000, ErrorMessage = "Keep the description under 5000 characters.")]
    public string Description { get; set; } = "";

    [StringLength(200, ErrorMessage = "Keep the creator under 200 characters.")]
    public string Creator { get; set; } = "";

    [Required(ErrorMessage = "Enter the record date.")]
    public string RecordDate { get; set; } = "";

    public bool Published { get; set; }

    [RegularExpression("^([A-Za-z0-9_-]{11})?$", ErrorMessage = "A YouTube ID has exactly 11 letters, digits, '-' or '_'.")]
    public string YouTubeId { get; set; } = "";

    public List<string> CategoryIds { get; set; } = [];

    public static ContentEditModel From(Project project) => new()
    {
        Version = project.Version,
        Title = project.Title,
        Description = project.Description,
        Creator = project.Creator,
        RecordDate = DateOnly.FromDateTime(project.CreatedAt.DateTime).ToString(DateFormat, CultureInfo.InvariantCulture),
        Published = !project.IsHidden,
        YouTubeId = project.YouTubeId ?? "",
        CategoryIds = [.. project.CategoryIds],
    };

    public Project ApplyTo(Project current) => current with
    {
        Version = Version,
        Title = Title.Trim(),
        Description = Description.Trim(),
        Creator = Creator.Trim(),
        CreatedAt = new DateTimeOffset(ParsedRecordDate().ToDateTime(TimeOnly.MinValue), current.CreatedAt.Offset),
        IsHidden = !Published,
        YouTubeId = string.IsNullOrWhiteSpace(YouTubeId) ? null : YouTubeId.Trim(),
        CategoryIds = CategoryIds.Distinct().ToList(),
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(RecordDate) && !DateOnly.TryParseExact(RecordDate, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            yield return new ValidationResult("Enter a valid record date.", [nameof(RecordDate)]);
        }
    }

    private DateOnly ParsedRecordDate() => DateOnly.ParseExact(RecordDate, DateFormat, CultureInfo.InvariantCulture);
}

public sealed class ArchiveProjectModel : IValidatableObject
{
    public int Version { get; set; }

    public bool Confirm { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Confirm)
        {
            yield return new ValidationResult("Confirm that source files are not deleted.", [nameof(Confirm)]);
        }
    }
}
