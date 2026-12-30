using System.ComponentModel.DataAnnotations;

namespace Workouts;

/// <summary>
/// What someone weighed on a day. AgreedTo is the version of the text about their data that they agreed to. Only the first
/// weight needs it.
/// </summary>
public sealed record WeightInput(
    [Required, NotInFuture, NotTooOld] DateOnly? Date,
    [Required] decimal? Weight,
    [Required] bool? InKilograms,
    [Agreement] int? AgreedTo) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Weights.IsOfAdult(Weight!.Value, InKilograms!.Value))
        {
            yield return new(Weights.AdultLimits, [nameof(Weight)]);
        }
    }
}
