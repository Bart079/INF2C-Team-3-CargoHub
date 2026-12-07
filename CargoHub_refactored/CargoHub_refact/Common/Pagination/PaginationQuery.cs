using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;

public class PaginationQuery : IValidatableObject
{
    public int? Page { get; set; }
    public int? Size { get; set; }

    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Sort { get; set; }

    // BindNever excludeert de variabele uit Swagger
    [BindNever]
    public bool HasPagination =>
        Page.HasValue || Size.HasValue;

    [BindNever]
    public int EffectivePage => Page ?? 1;
    [BindNever]
    public int EffectiveSize => Size ?? 20;

    [BindNever]
    public long Offset => ((long)EffectivePage - 1) * EffectiveSize;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Page.HasValue && Page.Value < 1)
        {
            yield return new ValidationResult(
                "Page must be greater than or equal to 1.",
                new[] { nameof(Page) });
        }

        if (Size.HasValue &&
            (Size.Value < 20 || Size.Value > 100))
        {
            yield return new ValidationResult(
                "Size must be between 20 and 100.",
                new[] { nameof(Size) });
        }

        if (From.HasValue && To.HasValue && From > To)
        {
            yield return new ValidationResult(
                "From cannot be later than To.",
                new[] { nameof(From), nameof(To) });
        }

        if (!string.IsNullOrWhiteSpace(Sort) &&
            !Sort.Equals("asc", StringComparison.OrdinalIgnoreCase) &&
            !Sort.Equals("desc", StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "Sort must be asc or desc.",
                new[] { nameof(Sort) });
        }
    }
}