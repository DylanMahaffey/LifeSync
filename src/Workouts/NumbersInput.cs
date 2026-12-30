using System.ComponentModel.DataAnnotations;
using Workouts.Data;

namespace Workouts;

/// <summary>
/// The numbers for every movement of a day, in the order of its day template. They come with the version of the template
/// that they were filled in for. The limits are far above what a real workout needs.
/// </summary>
public sealed record NumbersInput(
    [Required] DateTimeOffset? DayUpdatedAtUtc,
    [Required] bool? UsesKilograms,
    [Required, MaxLength(DayInput.MostMovements)] IReadOnlyList<MovementNumbers>? Movements) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Movements!.Any(movement => movement is null))
        {
            yield return new("A movement is missing.", [nameof(Movements)]);
        }
    }
}

/// <summary>The sets of one movement. See <see cref="PlannedMovement"/> for what the number of targets means.</summary>
public sealed record MovementNumbers(
    [Range(1, MovementNumbers.MostSets)] int? Sets,
    [Required, MaxLength(MovementNumbers.MostSets)] IReadOnlyList<TargetNumbers>? Targets) : IValidatableObject
{
    public const int MostSets = 50;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Targets!.Any(target => target is null) || (Targets!.Count > 1 && Targets.Count != Sets))
        {
            yield return new("A movement needs one target for all its sets, or one for each set.", [nameof(Targets)]);
        }
    }
}

public sealed record TargetNumbers(
    [Range(1, 1000)] int? Reps,
    [Range(1, 1000)] int? RepsTo,
    [Range(1, 21_600)] int? Seconds,
    [Range(typeof(decimal), "0.01", "9999", ParseLimitsInInvariantCulture = true)] decimal? Weight,
    bool InKilograms) : IValidatableObject
{
    public static TargetNumbers From(SetTarget target) =>
        new(target.Reps, target.RepsTo, target.Seconds, target.Weight, target.InKilograms);

    public SetTarget ToTarget() =>
        new() { Reps = Reps, RepsTo = RepsTo, Seconds = Seconds, Weight = Weight, InKilograms = InKilograms };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Reps is not null && Seconds is not null)
        {
            yield return new("A set is counted in reps or in time, not both.", [nameof(Seconds)]);
        }

        if (RepsTo is not null && !(RepsTo > Reps))
        {
            yield return new("A range of reps goes from a lower to a higher number.", [nameof(RepsTo)]);
        }

        if (Weight is { } weight && !Weights.HasFewDecimals(weight))
        {
            yield return new("Enter a weight with up to 2 decimals.", [nameof(Weight)]);
        }
    }
}
