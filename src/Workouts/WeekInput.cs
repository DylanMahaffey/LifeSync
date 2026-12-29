using System.ComponentModel.DataAnnotations;

namespace Workouts;

/// <summary>The date where the person is. The server can't know it, and it decides which week they are in now.</summary>
public sealed record TodayInput([Required, CloseToNow] DateOnly? Today);

/// <summary>The week that someone wants to be in now.</summary>
public sealed record CurrentWeekInput([Required] Guid? WeekId, [Required, CloseToNow] DateOnly? Today);

/// <summary>Allows the dates that it can be somewhere in the world, and a day more for clocks that are off.</summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
public sealed class CloseToNowAttribute() : ValidationAttribute("Check the date on your device.")
{
    public override bool IsValid(object? value) =>
        value is not DateOnly date || Math.Abs(date.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber) <= 2;
}
