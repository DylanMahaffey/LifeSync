using System.ComponentModel.DataAnnotations;

namespace Workouts;

/// <summary>
/// What someone weighed on a day. AgreedTo is the version of the text about their data that they agreed to. Only the first
/// weight needs it. The first date is the same as in web/src/weight.ts. Change both together.
/// </summary>
public sealed record WeightInput(
    [Required, NotInFuture] DateOnly? Date,
    [Required] decimal? Weight,
    [Required] bool? InKilograms,
    [Agreement] int? AgreedTo) : IValidatableObject
{
    private static readonly DateOnly FirstDate = new(2000, 1, 1); // Catches typing errors, and limits how many days there are.

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Date < FirstDate)
        {
            yield return new("Choose a date from January 1, 2000 on.", [nameof(Date)]);
        }

        if (!Weights.IsOfAdult(Weight!.Value, InKilograms!.Value))
        {
            yield return new(Weights.AdultLimits, [nameof(Weight)]);
        }
    }
}
