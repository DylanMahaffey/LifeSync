using Workouts.Data;

namespace Workouts;

/// <summary>
/// What someone could eat in a day, and how that was calculated: the calories that the body burns at rest, and those that
/// it burns with this much activity. IsLowest says that the calories would be lower without a limit. The protein is for
/// ProteinWeight, in kilograms, which is less than the weight for people who weigh a lot.
/// </summary>
public sealed record DailyNumbers(
    int Resting, int Burned, int Calories, bool IsLowest, int ProteinFrom, int ProteinTo, decimal ProteinPerKilogramFrom,
    decimal ProteinPerKilogramTo, int ProteinWeight, bool IsProteinWeightLower);

/// <summary>
/// Calculates calories and protein for a goal. These are estimates for healthy adults who aren't pregnant or
/// breastfeeding. Decision 13 says where the numbers come from.
/// </summary>
public static class Nutrition
{
    public const int AdultAge = 18;

    /// <summary>Below this body mass index, someone is underweight.</summary>
    private const decimal LowestHealthyIndex = 18.5m;

    /// <summary>Above this body mass index, more weight doesn't ask for more protein.</summary>
    private const decimal HighestProteinIndex = 30;

    public static bool IsUnderweight(decimal height, decimal weight, bool inKilograms) =>
        Weights.ToKilograms(weight, inKilograms) < WeightAt(LowestHealthyIndex, height);

    /// <summary>Fewer calories than this need a doctor. With the average of both formulas, it is the higher of the two.</summary>
    public static int LowestCalories(Formula formula) => formula is Formula.ForWomen ? 1200 : 1500;

    public static DailyNumbers Calculate(Goal goal, int year)
    {
        var kilograms = Weights.ToKilograms(goal.Weight, goal.InKilograms);
        var resting = (10 * kilograms) + (6.25m * goal.Height) - (5 * (year - goal.BirthYear)) + goal.Formula switch
        {
            Formula.ForWomen => -161,
            Formula.ForMen => 5,
            _ => -78,
        };
        var burned = RoundTo(10, resting * goal.Activity switch
        {
            Activity.Low => 1.4m,
            Activity.Moderate => 1.6m,
            Activity.High => 1.8m,
            _ => 2.0m,
        });
        var calories = goal.Kind switch
        {
            GoalKind.LoseWeight => burned - (goal.Pace is Pace.Gentle ? 250 : 500),
            GoalKind.BuildMuscle => RoundTo(10, burned * 1.1m),
            _ => burned,
        };

        var lowest = LowestCalories(goal.Formula);
        var (from, to) = goal.Kind is GoalKind.Maintain ? (1.4m, 2.0m) : (1.6m, 2.2m);
        var highestWeight = WeightAt(HighestProteinIndex, goal.Height);
        var proteinWeight = Math.Min(kilograms, highestWeight);
        return new(RoundTo(10, resting), burned, Math.Max(calories, lowest), calories < lowest,
            RoundTo(5, proteinWeight * from), RoundTo(5, proteinWeight * to), from, to,
            RoundTo(1, proteinWeight), kilograms > highestWeight);
    }

    /// <summary>The kilograms that give someone of this height this body mass index.</summary>
    private static decimal WeightAt(decimal index, decimal height) => index * height * height / 10_000;

    private static int RoundTo(int step, decimal number) => (int)Math.Round(number / step, MidpointRounding.AwayFromZero) * step;
}
