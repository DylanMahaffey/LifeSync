using System.ComponentModel.DataAnnotations;
using Workouts.Data;

namespace Workouts;

/// <summary>
/// A goal, and what it takes to calculate its numbers. The height is in centimeters. The limits are the same as in
/// web/src/goal.ts. Change both together.
/// </summary>
/// <remarks>
/// That someone is an adult who isn't pregnant or breastfeeding isn't stored, because it is only needed now. AgreedTo is
/// the version of the text about their data that they agreed to for a new goal. A change has UpdatedAtUtc instead, which
/// says when the version that was changed had been saved.
/// </remarks>
public sealed record GoalInput(
    [Required, EnumDataType(typeof(GoalKind))] GoalKind? Kind,
    [EnumDataType(typeof(Pace))] Pace? Pace,
    [Required, Range(1900, 2100)] int? BirthYear,
    [Required, Range(typeof(decimal), "100", "250", ParseLimitsInInvariantCulture = true)] decimal? Height,
    [Required] decimal? Weight,
    [Required] bool? InKilograms,
    [Required, EnumDataType(typeof(Activity))] Activity? Activity,
    [Required, EnumDataType(typeof(Formula))] Formula? Formula,
    bool CanUseNumbers,
    [Agreement] int? AgreedTo,
    DateTimeOffset? UpdatedAtUtc) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!CanUseNumbers || DateTime.UtcNow.Year - BirthYear < Nutrition.AdultAge)
        {
            yield return new("These numbers are only for adults who aren't pregnant or breastfeeding.", [nameof(CanUseNumbers)]);
        }

        if (AgreedTo is null == UpdatedAtUtc is null)
        {
            yield return new("A new goal needs an agreement, and a change needs the version that was changed.", [nameof(AgreedTo)]);
        }

        if (Kind is GoalKind.LoseWeight != Pace is not null)
        {
            yield return new("Only losing weight has a pace, and it needs one.", [nameof(Pace)]);
        }

        if (decimal.Round(Height!.Value, 1) != Height)
        {
            yield return new("Enter a height with up to 1 decimal.", [nameof(Height)]);
        }

        if (!Weights.IsOfAdult(Weight!.Value, InKilograms!.Value))
        {
            yield return new(Weights.AdultLimits, [nameof(Weight)]);
        }
        else if (Kind is GoalKind.LoseWeight && Nutrition.IsUnderweight(Height!.Value, Weight.Value, InKilograms.Value))
        {
            yield return new("At this height and weight, losing weight isn't healthy for most people. Choose another goal, or ask a doctor or dietitian.", [nameof(Kind)]);
        }
    }
}

/// <summary>What someone wants instead of the calculated numbers. Null for what should be calculated.</summary>
public sealed record OwnNumbersInput(
    [Range(1, 10_000)] int? Calories, [Range(1, 500)] int? ProteinFrom, [Range(1, 500)] int? ProteinTo) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ProteinFrom is null != ProteinTo is null || ProteinFrom > ProteinTo)
        {
            yield return new("Protein goes from a lower to a higher number.", [nameof(ProteinTo)]);
        }
    }
}

/// <summary>Someone's own numbers, and when the goal that they are for had been saved.</summary>
public sealed record OwnNumbersEdit([Required] DateTimeOffset? UpdatedAtUtc, [Required] OwnNumbersInput? Numbers);

/// <summary>Whether the start page stops asking for a goal.</summary>
public sealed record HiddenInput([Required] bool? IsHidden);
