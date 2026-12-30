using System.ComponentModel.DataAnnotations;
using LifeSync;

namespace Workouts;

/// <summary>What the form sends. The limits are far above what a real workout needs.</summary>
public sealed record DayInput(
    [Required, StringLength(DayInput.TitleLength)] string? Title,
    [Required, MinLength(1), MaxLength(DayInput.MostMovements)] IReadOnlyList<string>? Movements) : IValidatableObject
{
    public const int TitleLength = 100;
    public const int MovementLength = 100;
    public const int MostMovements = 100;

    /// <summary>Checks the name of each movement, which attributes don't reach.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Movements!.Any(name => string.IsNullOrWhiteSpace(name) || name.Length > MovementLength))
        {
            yield return new($"Each movement needs 1 to {MovementLength} characters.", [nameof(Movements)]);
        }
    }
}

/// <summary>A day to add. The page sends the same ID when it tries again, so that the day isn't added twice.</summary>
public sealed record NewDay([Required, NewId] Guid? Id, [Required] DayInput? Day);

/// <summary>An edited day, and when the version that was edited had been saved.</summary>
public sealed record DayEdit([Required] DateTimeOffset? UpdatedAtUtc, [Required] DayInput? Day);
