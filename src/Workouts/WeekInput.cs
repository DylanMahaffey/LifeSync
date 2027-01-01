using System.ComponentModel.DataAnnotations;

namespace Workouts;

/// <summary>
/// The program that gets a week, the last week that the page shows, and the date where the person is. When there is a week
/// after that one, it was already added. The server can't know the date, and it decides which week they are in now.
/// </summary>
public sealed record NewWeekInput([Required] Guid? ProgramId, [Required] Guid? LastWeekId, [Required, CloseToNow] DateOnly? Today);

/// <summary>The date where the person is, on which they switch to a program.</summary>
public sealed record SwitchInput([Required, CloseToNow] DateOnly? Today);

/// <summary>The week of the current program that someone wants to be in now.</summary>
public sealed record CurrentWeekInput([Required] Guid? WeekId, [Required, CloseToNow] DateOnly? Today);

/// <summary>Allows the dates that it can be somewhere in the world, and a day more for clocks that are off.</summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
public class CloseToNowAttribute() : ValidationAttribute("Check the date on your device.")
{
    public override bool IsValid(object? value) => value is not DateOnly date || Math.Abs(DaysFromNow(date)) <= 2;

    /// <summary>Negative for a date in the past.</summary>
    protected static int DaysFromNow(DateOnly date) => date.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;
}

/// <summary>
/// The first day that something can be logged for. Catches typing errors, and limits how many days there are. The same as in
/// web/src/dates.ts. Change both together.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class NotTooOldAttribute() : ValidationAttribute("Choose a date from January 1, 2000 on.")
{
    public override bool IsValid(object? value) => value is not DateOnly date || date.Year >= 2000;
}

/// <summary>
/// Limits how far ahead someone can look, which also keeps counting on from the date possible. The calendar's WeekPage.tsx
/// offers weeks up to this limit. Change both together.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class UpToAYearAheadAttribute : CloseToNowAttribute
{
    public override bool IsValid(object? value) => value is not DateOnly date || DaysFromNow(date) <= 366;
}

/// <summary>Also allows every date in the past.</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class NotInFutureAttribute : CloseToNowAttribute
{
    public override bool IsValid(object? value) => base.IsValid(value) || value is DateOnly date && DaysFromNow(date) < 0;
}

/// <summary>
/// Allows days up to the server's today. That one can already be over where it is tomorrow, so this can't refuse it.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class CanBeOverAttribute : CloseToNowAttribute
{
    public override bool IsValid(object? value) => value is not DateOnly date || DaysFromNow(date) <= 0;
}
