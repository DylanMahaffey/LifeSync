using System.ComponentModel.DataAnnotations;

namespace LifeSync;

/// <summary>Allows the dates that it can be somewhere in the world, and a day more for clocks that are off.</summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
public class CloseToNowAttribute() : ValidationAttribute("Check the date on your device.")
{
    public override bool IsValid(object? value) => value is not DateOnly date || Math.Abs(DaysFromNow(date)) <= 2;

    /// <summary>Negative for a date in the past.</summary>
    protected static int DaysFromNow(DateOnly date) => date.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;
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
