using System.ComponentModel.DataAnnotations;
using LifeSync;

namespace Workouts;

/// <summary>The program that the page shows, and the day template to do on the date. Without one, it is a rest day.</summary>
public sealed record ChangedDateInput([Required] Guid? ProgramId, Guid? DayId);

/// <summary>
/// Allows the days that can be one to seven days ahead somewhere in the world. The server's today can still be to come where
/// it is yesterday, so this can't refuse it. The page only offers the days after today. The same number of days as in
/// web/src/sessions.ts. Change both together.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class CanBeAheadAttribute : CloseToNowAttribute
{
    private const int DaysAhead = 7;

    public override bool IsValid(object? value) => value is not DateOnly date || DaysFromNow(date) is >= 0 and <= DaysAhead + 1;
}
