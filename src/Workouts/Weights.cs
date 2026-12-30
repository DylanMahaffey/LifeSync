namespace Workouts;

internal static class Weights
{
    private const decimal KilogramsPerPound = 0.45359237m;

    public static decimal ToKilograms(decimal weight, bool inKilograms) => inKilograms ? weight : weight * KilogramsPerPound;
}
