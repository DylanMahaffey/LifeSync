using System.ComponentModel.DataAnnotations;

namespace Workouts;

/// <summary>
/// What people agree to before anything about their body is stored. The texts are in web/src/GoalForm.tsx and
/// web/src/WeightPage.tsx.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class AgreementAttribute() : ValidationAttribute("The text that you agree to has changed. Reload the page to read it.")
{
    /// <summary>The version of both texts. Raise it when one of them changes, and in web/src/agreement.ts too.</summary>
    public const int Version = 2;

    public override bool IsValid(object? value) => value is null or Version;
}
