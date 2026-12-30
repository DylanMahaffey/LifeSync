namespace Workouts;

internal static class Weights
{
    public const string AdultLimits = "Enter a weight from 25 to 400 kg, or 56 to 881 lb, with up to 2 decimals.";
    private const decimal KilogramsPerPound = 0.45359237m;

    public static decimal ToKilograms(decimal weight, bool inKilograms) => inKilograms ? weight : weight * KilogramsPerPound;

    /// <summary>Whether a weight has up to 2 decimals. The same as in web/src/numbers.ts. Change both together.</summary>
    public static bool HasFewDecimals(decimal weight) => decimal.Round(weight, 2) == weight;

    /// <summary>Whether an adult can weigh this. The limits are the same as in web/src/weight.ts. Change both together.</summary>
    public static bool IsOfAdult(decimal weight, bool inKilograms) =>
        ToKilograms(weight, inKilograms) is >= 25 and <= 400 && HasFewDecimals(weight);
}
