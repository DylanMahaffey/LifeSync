using System.ComponentModel.DataAnnotations;

namespace Workouts;

/// <summary>
/// A whole workout, as it is sent and read. One that is still open can start without any movements. The limits are far above what a real workout needs.
/// </summary>
public sealed record WorkoutInput(
    [Required, NotTooOld] DateOnly? Date,
    [Required, StringLength(DayInput.TitleLength)] string? Title,
    [Required] bool? IsFinished,
    [Required, MaxLength(DayInput.MostMovements)] IReadOnlyList<LoggedMovementInput>? Movements) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Movements!.Any(movement => movement is null))
        {
            yield return new("A movement is missing.", [nameof(Movements)]);
        }
        else if (IsFinished!.Value && Movements!.All(movement => movement.Sets is null or []))
        {
            yield return new("Log at least one set first.", [nameof(Movements)]);
        }

        // It can already be tomorrow where the person is.
        if (Date > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1))
        {
            yield return new("Choose today or an earlier date.", [nameof(Date)]);
        }
    }
}

/// <summary>See <see cref="Data.LoggedMovement"/>.</summary>
public sealed record LoggedMovementInput(
    [Required, StringLength(DayInput.MovementLength)] string? Name,
    [Required] MovementNumbers? Plan,
    [Required, MaxLength(MovementNumbers.MostSets)] IReadOnlyList<TargetNumbers>? Sets) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Sets!.Any(set => set is null || (set.Reps is null && set.Seconds is null) || set.RepsTo is not null))
        {
            yield return new("Each set needs one number of reps, or a time.", [nameof(Sets)]);
        }
    }
}

/// <summary>
/// A workout to add. The page makes its ID, and sends the same one when it tries again, so that the workout isn't added twice.
/// </summary>
public sealed record NewWorkout([Required] Guid? Id, [Required] WorkoutInput? Workout) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Id!.Value.Version != 7)
        {
            yield return new("The ID isn't a version 7 UUID.", [nameof(Id)]);
        }
    }
}

/// <summary>A changed workout, and when the version that was changed had been saved.</summary>
public sealed record WorkoutEdit([Required] DateTimeOffset? UpdatedAtUtc, [Required] WorkoutInput? Workout);
