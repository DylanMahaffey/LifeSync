using Workouts.Data;

namespace Workouts.Tests;

public class NutritionTests
{
    private const int Year = 2027;

    /// <summary>Someone of 35 who is 180 cm and 80 kg, and moderately active.</summary>
    private static Goal Someone(GoalKind kind, Pace? pace = null) => new()
    {
        OwnerId = Guid.Empty,
        Kind = kind,
        Pace = pace,
        BirthYear = 1992,
        Height = 180,
        Weight = 80,
        InKilograms = true,
        Activity = Activity.Moderate,
        Formula = Formula.ForMen,
    };

    [Theory]
    [InlineData(GoalKind.LoseWeight, Pace.Gentle, 2560, 130, 175)]
    [InlineData(GoalKind.LoseWeight, Pace.Standard, 2310, 130, 175)]
    [InlineData(GoalKind.LoseFatBuildMuscle, null, 2810, 130, 175)]
    [InlineData(GoalKind.Maintain, null, 2810, 110, 160)]
    [InlineData(GoalKind.BuildMuscle, null, 3090, 130, 175)]
    public void Every_goal_has_its_own_numbers(GoalKind kind, Pace? pace, int calories, int proteinFrom, int proteinTo)
    {
        var numbers = Nutrition.Calculate(Someone(kind, pace), Year);
        Assert.Equal((1760, 2810), (numbers.Resting, numbers.Burned)); // 800 + 1125 - 175 + 5, and 1.6 times that.
        Assert.Equal((calories, false), (numbers.Calories, numbers.IsLowest));
        Assert.Equal((proteinFrom, proteinTo), (numbers.ProteinFrom, numbers.ProteinTo));
        Assert.Equal((80, false), (numbers.ProteinWeight, numbers.IsProteinWeightLower));
    }

    [Theory]
    [InlineData(Formula.ForMen, 1760)]
    [InlineData(Formula.Average, 1670)]
    [InlineData(Formula.ForWomen, 1590)]
    public void The_formula_can_be_chosen(Formula formula, int resting)
    {
        var goal = Someone(GoalKind.Maintain);
        goal.Formula = formula;
        Assert.Equal(resting, Nutrition.Calculate(goal, Year).Resting);
    }

    [Theory]
    [InlineData(Activity.Low, 2460)]
    [InlineData(Activity.Moderate, 2810)]
    [InlineData(Activity.High, 3160)]
    [InlineData(Activity.VeryHigh, 3510)]
    public void More_activity_burns_more(Activity activity, int burned)
    {
        var goal = Someone(GoalKind.Maintain);
        goal.Activity = activity;
        Assert.Equal(burned, Nutrition.Calculate(goal, Year).Burned);
    }

    [Fact]
    public void A_weight_in_pounds_gives_the_same()
    {
        var goal = Someone(GoalKind.BuildMuscle);
        (goal.Weight, goal.InKilograms) = (176.37m, false);
        Assert.Equal(Nutrition.Calculate(Someone(GoalKind.BuildMuscle), Year), Nutrition.Calculate(goal, Year));
    }

    [Theory]
    [InlineData(GoalKind.LoseWeight, Formula.ForWomen, 1200)]
    [InlineData(GoalKind.LoseWeight, Formula.ForMen, 1500)]
    [InlineData(GoalKind.LoseWeight, Formula.Average, 1500)]
    [InlineData(GoalKind.Maintain, Formula.ForWomen, 1200)]
    public void Calories_never_go_below_the_limit(GoalKind kind, Formula formula, int lowest)
    {
        var goal = Someone(kind, kind is GoalKind.LoseWeight ? Pace.Standard : null);
        (goal.BirthYear, goal.Height, goal.Weight) = (1947, 150, 45);
        (goal.Activity, goal.Formula) = (Activity.Low, formula);
        var numbers = Nutrition.Calculate(goal, Year);
        Assert.Equal((lowest, true), (numbers.Calories, numbers.IsLowest));
    }

    [Fact]
    public void Protein_stops_rising_for_people_who_weigh_a_lot()
    {
        var goal = Someone(GoalKind.LoseWeight, Pace.Standard);
        goal.Weight = 150;
        var numbers = Nutrition.Calculate(goal, Year);
        Assert.Equal((97, true), (numbers.ProteinWeight, numbers.IsProteinWeightLower)); // A body mass index of 30.
        Assert.Equal((155, 215), (numbers.ProteinFrom, numbers.ProteinTo));
    }

    [Theory]
    [InlineData(59, true)]
    [InlineData(60, false)]
    public void Someone_is_underweight_below_an_index_of_18_and_a_half(int weight, bool isUnderweight) =>
        Assert.Equal(isUnderweight, Nutrition.IsUnderweight(180, weight, true));
}
