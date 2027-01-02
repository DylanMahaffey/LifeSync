using System.ComponentModel.DataAnnotations;
using LifeSync;

namespace Recipes;

/// <summary>What someone plans to eat, and at what time if they said so. It is one of their recipes when that has an ID.</summary>
public sealed record MealInput([Required, StringLength(RecipeInput.TitleLength)] string? Name, TimeOnly? Time, Guid? RecipeId);

/// <summary>A meal to add. The page sends the same ID when it tries again, so that the meal isn't added twice.</summary>
public sealed record NewMeal([Required, NewId] Guid? Id, [Required, CanBePlanned] DateOnly? Date, [Required] MealInput? Meal);

/// <summary>
/// Allows today until the end of next week, wherever in the world the person is. The page knows their date, and only offers
/// those days: see canPlan in web/src/meals.ts. Change both together.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class CanBePlannedAttribute() : ValidationAttribute("Meals can only be planned from today until the end of next week.")
{
    public override bool IsValid(object? value)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return value is not DateOnly date || (date >= today.AddDays(-1) && date <= EndOfNextWeek(today.AddDays(1)));
    }

    /// <summary>The second Sunday from a date on, counting the date itself.</summary>
    private static DateOnly EndOfNextWeek(DateOnly date) => date.AddDays(((7 - (int)date.DayOfWeek) % 7) + 7);
}
