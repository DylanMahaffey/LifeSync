using Workouts.Data;

namespace Workouts.Tests;

public class ProgressionTests
{
    private static readonly DateOnly RoundStart = new(2026, 12, 21);

    private static SetTarget Reps(int? from, int? to = null, decimal? weight = 100, bool inKilograms = false) =>
        new() { Reps = from, RepsTo = to, Weight = weight, InKilograms = inKilograms };

    private static SetTarget Time(int seconds) => new() { Seconds = seconds };

    private static PlannedMovement Plan(int? sets, params SetTarget[] targets) => new()
    {
        Weekday = 1,
        DayTemplateId = Guid.Empty,
        MovementId = Guid.Empty,
        Repeat = 0,
        Sets = sets,
        Targets = [.. targets],
    };

    private static (DateOnly, LoggedMovement) Did(int day, params SetTarget[] sets) =>
        (RoundStart.AddDays(day), new() { Position = 0, MovementId = Guid.Empty, Sets = [.. sets] });

    /// <summary>Sets of the planned 100 lb.</summary>
    private static (DateOnly, LoggedMovement) DidReps(int day, params int[] reps) => Did(day, [.. reps.Select(count => Reps(count))]);

    private static Suggestion? Suggest(PlannedMovement planned, params (DateOnly, LoggedMovement)[] logs) =>
        Progression.Suggest(planned, logs, RoundStart);

    [Theory]
    [InlineData(5, null, 5, 5, 5)] // Heavy, with one number.
    [InlineData(8, 12, 12, 12, 13)]
    [InlineData(20, 25, 25, 25, 25)] // Light, with many reps.
    [InlineData(8, 12, 12, 12, 12, 4)] // An extra set doesn't matter.
    public void Reaching_the_goal_with_every_set_suggests_more(int from, int? to, params int[] reps) =>
        Assert.Equal(Suggestion.Up, Suggest(Plan(3, Reps(from, to)), DidReps(0, reps)));

    [Theory]
    [InlineData(12, 12, 11)]
    [InlineData(12, 12)] // A set is missing.
    [InlineData(8, 8, 8)] // Within the range, but not at the top.
    [InlineData(7, 7, 7)] // Too few, but only once.
    [InlineData]
    public void Anything_else_on_one_day_suggests_nothing(params int[] reps) =>
        Assert.Null(Suggest(Plan(3, Reps(8, 12)), DidReps(0, reps)));

    [Fact]
    public void The_goal_has_to_be_reached_every_time()
    {
        var plan = Plan(1, Reps(8, 12));
        Assert.Equal(Suggestion.Up, Suggest(plan, DidReps(0, 12), DidReps(3, 12)));
        Assert.Null(Suggest(plan, DidReps(0, 12), DidReps(3, 11)));
        Assert.Equal(Suggestion.Up, Suggest(plan, DidReps(0, 12), DidReps(3))); // Skipped, which says nothing.
        Assert.Equal(Suggestion.Up, Suggest(plan, DidReps(-3, 5), DidReps(0, 12))); // The round before doesn't count.
    }

    [Fact]
    public void Falling_short_on_more_than_one_day_suggests_less()
    {
        var plan = Plan(2, Reps(8, 12));
        Assert.Equal(Suggestion.Down, Suggest(plan, DidReps(0, 8, 7), DidReps(2, 12, 12), DidReps(4, 9, 6)));
        Assert.Null(Suggest(plan, DidReps(0, 7, 7), DidReps(0, 7, 7), DidReps(2, 8, 8))); // Twice on the same day.
        Assert.Equal(Suggestion.Down, Suggest(Plan(2, Reps(5)), DidReps(0, 5, 4), DidReps(2, 4, 4)));
    }

    [Fact]
    public void A_movement_that_was_done_on_one_day_of_the_round_also_looks_at_the_last_day_before()
    {
        var plan = Plan(1, Reps(8, 12));
        Assert.Equal(Suggestion.Down, Suggest(plan, DidReps(-7, 7), DidReps(0, 7)));
        Assert.Null(Suggest(plan, DidReps(-7, 7), DidReps(-4, 8), DidReps(0, 7)));
        Assert.Null(Suggest(plan, DidReps(-7, 7), DidReps(-4, 7), DidReps(0, 8), DidReps(2, 7)));
        Assert.Null(Suggest(plan, DidReps(-7, 7), DidReps(-4, 7))); // Not done in this round.
    }

    [Fact]
    public void Less_weight_than_planned_doesnt_reach_the_goal_and_more_weight_doesnt_fall_short()
    {
        var plan = Plan(1, Reps(8, 12));
        Assert.Null(Suggest(plan, Did(0, Reps(12, weight: 95))));
        Assert.Null(Suggest(plan, Did(0, Reps(12, weight: null))));
        Assert.Equal(Suggestion.Up, Suggest(plan, Did(0, Reps(12, weight: 105))));
        Assert.Null(Suggest(plan, Did(0, Reps(6, weight: 105)), Did(2, Reps(6, weight: 105))));
        Assert.Equal(Suggestion.Down, Suggest(plan, Did(0, Reps(6, weight: 95)), Did(2, Reps(6, weight: 95))));
        Assert.Equal(Suggestion.Up, Suggest(Plan(1, Reps(8, 12, null)), Did(0, Reps(12, weight: null))));
    }

    [Fact]
    public void A_weight_may_be_logged_in_the_other_unit()
    {
        // 135 lb is 61.23 kg, and is shown as 61.2.
        Assert.Equal(Suggestion.Up, Suggest(Plan(1, Reps(5, weight: 135)), Did(0, Reps(5, weight: 61.2m, inKilograms: true))));
        Assert.Null(Suggest(Plan(1, Reps(5, weight: 135)), Did(0, Reps(5, weight: 61, inKilograms: true))));
    }

    [Fact]
    public void Sets_with_their_own_numbers_are_each_compared_with_their_own()
    {
        var plan = Plan(2, Reps(5, weight: 200), Reps(10, 12, 150));
        Assert.Equal(Suggestion.Up, Suggest(plan, Did(0, Reps(5, weight: 200), Reps(12, weight: 150))));
        Assert.Null(Suggest(plan, Did(0, Reps(12, weight: 150), Reps(5, weight: 200))));
    }

    [Fact]
    public void Time_counts_like_reps()
    {
        Assert.Equal(Suggestion.Up, Suggest(Plan(2, Time(60)), Did(0, Time(60), Time(75))));
        Assert.Equal(Suggestion.Down, Suggest(Plan(1, Time(60)), Did(0, Time(50)), Did(2, Time(59))));
        Assert.Null(Suggest(Plan(1, Time(60)), Did(0, Reps(100)), Did(2, Reps(1)))); // Counted in another way.
    }

    [Fact]
    public void Without_a_goal_there_is_nothing_to_suggest()
    {
        Assert.Null(Suggest(Plan(3), DidReps(0, 5, 5, 5)));
        Assert.Null(Suggest(Plan(3, Reps(null)), DidReps(0, 5, 5, 5)));
        Assert.Equal(Suggestion.Up, Suggest(Plan(null, Reps(5)), DidReps(0, 5, 5))); // Without a number of sets, those that were done count.
    }

    [Fact]
    public void A_log_is_only_for_the_numbers_that_it_was_planned_with()
    {
        var plan = Plan(3, Reps(8, 12, 62.5m));
        LoggedMovement Logged(int? sets, params SetTarget[] targets) =>
            new() { Position = 0, MovementId = plan.MovementId, PlannedSets = sets, Targets = [.. targets] };

        Assert.True(Progression.IsFor(plan, Logged(3, Reps(8, 12, 62.50m))));
        Assert.False(Progression.IsFor(plan, Logged(4, Reps(8, 12, 62.5m))));
        Assert.False(Progression.IsFor(plan, Logged(3, Reps(8, 12, 65))));
        Assert.False(Progression.IsFor(plan, Logged(3)));
        var other = Logged(3, Reps(8, 12, 62.5m));
        other.MovementId = Guid.CreateVersion7();
        Assert.False(Progression.IsFor(plan, other));
    }
}
