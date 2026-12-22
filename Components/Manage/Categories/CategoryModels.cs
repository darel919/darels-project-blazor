using System.ComponentModel.DataAnnotations;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Components.Manage.Categories;

public sealed class CategoryFormModel
{
    public int Version { get; set; } = 1;

    [Required(ErrorMessage = "Enter a title.")]
    [StringLength(100, ErrorMessage = "Keep the title under 100 characters.")]
    public string Title { get; set; } = "";

    [StringLength(1000, ErrorMessage = "Keep the description under 1000 characters.")]
    public string Description { get; set; } = "";

    public bool IsHidden { get; set; }

    public bool IsExclusive { get; set; }

    public static CategoryFormModel From(Category category) => new()
    {
        Version = category.Version,
        Title = category.Title,
        Description = category.Description,
        IsHidden = category.IsHidden,
        IsExclusive = category.IsExclusive,
    };

    public Category ApplyTo(Category current) => current with
    {
        Version = Version,
        Title = Title.Trim(),
        Description = Description.Trim(),
        IsHidden = IsHidden,
        IsExclusive = IsExclusive,
        UpdatedAt = DateTimeOffset.UtcNow,
    };
}

public sealed class CategoryOrderModel
{
    public string Command { get; set; } = "";
}

public sealed class CategoryDeleteModel : IValidatableObject
{
    [Required]
    public string Id { get; set; } = "";

    public int Version { get; set; }

    public bool Confirm { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Confirm)
        {
            yield return new ValidationResult("Confirm that projects are not deleted.", [nameof(Confirm)]);
        }
    }
}
