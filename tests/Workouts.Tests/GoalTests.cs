using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Workouts.Data;

namespace Workouts.Tests;

public class GoalTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private const string Address = "/api/goal";

    private static JsonObject Answers(params (string Name, JsonNode? Value)[] changes)
    {
        var answers = new JsonObject
        {
            ["kind"] = "LoseWeight",
            ["pace"] = "Gentle",
            ["birthYear"] = DateTime.UtcNow.Year - 18,
            ["height"] = 177.8,
            ["weight"] = 176.5,
            ["inKilograms"] = false,
            ["activity"] = "Moderate",
            ["formula"] = "ForWomen",
            ["canUseNumbers"] = true,
            ["agreedTo"] = 2,
            ["updatedAtUtc"] = null,
        };
        foreach (var (name, value) in changes)
        {
            answers[name] = value;
        }

        return answers;
    }

    private static Task<HttpResponseMessage> SaveAsync(HttpClient http, params (string Name, JsonNode? Value)[] changes) =>
        http.PutAsJsonAsync(Address, Answers(changes));

    /// <summary>Changes the goal that is there now.</summary>
    private static async Task<HttpResponseMessage> ChangeAsync(HttpClient http, params (string Name, JsonNode? Value)[] changes) =>
        await SaveAsync(http, [.. changes, ("agreedTo", null), ("updatedAtUtc", (await GetAsync(http)).Goal!.UpdatedAtUtc)]);

    private static Task<HttpResponseMessage> SaveNumbersAsync(
        HttpClient http, DateTime updatedAtUtc, int? calories, int? proteinFrom = null, int? proteinTo = null) =>
        http.PutAsJsonAsync($"{Address}/numbers", new { updatedAtUtc, numbers = new { calories, proteinFrom, proteinTo } });

    private static async Task<GoalState> GetAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<GoalState>(Address, TestContext.Current.CancellationToken))!;

    [Fact]
    public async Task Someone_sets_changes_and_deletes_their_goal()
    {
        var http = app.SignedIn();
        Assert.Equal(new GoalState(false, false, null), await GetAsync(http));

        (await SaveAsync(http)).EnsureSuccessStatusCode();
        var goal = (await GetAsync(http)).Goal!;
        Assert.Equal((GoalKind.LoseWeight, Pace.Gentle, DateTime.UtcNow.Year - 18, 177.8m), (goal.Kind, goal.Pace, goal.BirthYear, goal.Height));
        Assert.Equal((176.5m, false, Activity.Moderate, Formula.ForWomen), (goal.Weight, goal.InKilograms, goal.Activity, goal.Formula));
        Assert.Equal(goal.Calculated.Burned - 250, goal.Calculated.Calories);
        Assert.Equal((1200, new OwnNumbersInput(null, null, null)), (goal.LowestCalories, goal.Own));

        (await ChangeAsync(http, ("kind", "BuildMuscle"), ("pace", null))).EnsureSuccessStatusCode();
        Assert.Equal((GoalKind.BuildMuscle, null), ((await GetAsync(http)).Goal!.Kind, (await GetAsync(http)).Goal!.Pace));

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync(Address)).StatusCode);
        Assert.Equal(new GoalState(true, false, null), await GetAsync(http)); // And isn't asked for a new one.
    }

    [Fact]
    public async Task Nothing_is_stored_without_an_agreement()
    {
        var http = app.SignedIn();
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(http, ("agreedTo", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAsync(http, ("agreedTo", null), ("updatedAtUtc", DateTime.UtcNow))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(http, ("agreedTo", 1))).StatusCode); // An older text.
        Assert.Null((await GetAsync(http)).Goal);

        // A page that was left open can't bring back what was deleted.
        (await SaveAsync(http)).EnsureSuccessStatusCode();
        var opened = (await GetAsync(http)).Goal!.UpdatedAtUtc;
        (await http.DeleteAsync(Address)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAsync(http, ("agreedTo", null), ("updatedAtUtc", opened))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SaveNumbersAsync(http, opened, 2000)).StatusCode);
        Assert.Null((await GetAsync(http)).Goal);
    }

    [Fact]
    public async Task The_agreement_is_remembered_and_deleting_leaves_nothing()
    {
        var http = app.SignedIn();
        (await SaveAsync(http, ("weight", 187.65))).EnsureSuccessStatusCode();
        await using var scope = app.Services.CreateAsyncScope();
        var goals = scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>().Goals.AsNoTracking().Where(goal => goal.Weight == 187.65m);
        var goal = await goals.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, goal.AgreedTo);
        Assert.InRange(goal.AgreedAtUtc, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);

        // A later change isn't a new agreement.
        (await ChangeAsync(http, ("weight", 187.65))).EnsureSuccessStatusCode();
        Assert.Equal(goal.AgreedAtUtc, (await goals.SingleAsync(TestContext.Current.CancellationToken)).AgreedAtUtc);

        (await http.DeleteAsync(Address)).EnsureSuccessStatusCode();
        Assert.False(await goals.AnyAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_goal_also_starts_and_deletes_the_weights()
    {
        var http = app.SignedIn();
        async Task<WeightState> GetWeightsAsync() =>
            (await http.GetFromJsonAsync<WeightState>("/api/weights", TestContext.Current.CancellationToken))!;

        (await SaveAsync(http, ("weight", 80), ("inKilograms", true))).EnsureSuccessStatusCode();
        var weights = await GetWeightsAsync();
        Assert.Equal((true, true), (weights.IsTracked, weights.InKilograms)); // In the unit of the goal.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        (await http.PutAsJsonAsync("/api/weights", new { date = today, weight = 80, inKilograms = true })).EnsureSuccessStatusCode();
        Assert.Single((await GetWeightsAsync()).Weights);

        (await http.DeleteAsync(Address)).EnsureSuccessStatusCode();
        weights = await GetWeightsAsync();
        Assert.False(weights.IsTracked);
        Assert.Empty(weights.Weights);

        // Deleting only the weights keeps the goal, and changing the goal doesn't start them again.
        (await SaveAsync(http)).EnsureSuccessStatusCode();
        (await http.DeleteAsync("/api/weights")).EnsureSuccessStatusCode();
        (await ChangeAsync(http)).EnsureSuccessStatusCode();
        Assert.False((await GetWeightsAsync()).IsTracked);
    }

    public static TheoryData<string, object?> Wrong => new()
    {
        { "kind", null }, { "kind", "Fly" }, { "kind", 9 }, { "kind", "Maintain" }, // The last one can't have a pace.
        { "pace", null }, { "birthYear", 1899 }, { "birthYear", null }, { "birthYear", DateTime.UtcNow.Year - 17 },
        { "height", 99 }, { "height", 251 }, { "height", 177.85 }, { "height", null }, { "weight", 55 }, { "weight", 882 }, { "weight", 180.125 }, { "weight", null },
        { "inKilograms", null }, { "activity", null }, { "activity", 7 }, { "formula", null }, { "canUseNumbers", false },
        { "weight", 128 }, // Underweight at this height, so losing more isn't offered.
    };

    [Theory]
    [MemberData(nameof(Wrong))]
    public async Task Wrong_answers_are_refused(string name, object? value)
    {
        var http = app.SignedIn();
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(http, (name, value is null ? null : JsonValue.Create(value)))).StatusCode);
        Assert.Null((await GetAsync(http)).Goal);
    }

    [Fact]
    public async Task Someone_who_is_underweight_can_have_another_goal()
    {
        var http = app.SignedIn();
        (await SaveAsync(http, ("weight", 128), ("kind", "BuildMuscle"), ("pace", null))).EnsureSuccessStatusCode();
        Assert.Contains("isn't healthy", await (await ChangeAsync(http, ("weight", 128))).Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task People_can_choose_their_own_numbers()
    {
        var http = app.SignedIn();
        (await SaveAsync(http)).EnsureSuccessStatusCode();
        async Task<HttpResponseMessage> ChooseAsync(int? calories, int? proteinFrom, int? proteinTo) =>
            await SaveNumbersAsync(http, (await GetAsync(http)).Goal!.UpdatedAtUtc, calories, proteinFrom, proteinTo);

        (await ChooseAsync(1200, 100, 100)).EnsureSuccessStatusCode();
        Assert.Equal(new OwnNumbersInput(1200, 100, 100), (await GetAsync(http)).Goal!.Own);

        var tooFew = await ChooseAsync(1199, 100, 100);
        Assert.Equal(HttpStatusCode.BadRequest, tooFew.StatusCode);
        Assert.Contains("doctor", await tooFew.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        foreach (var (from, to) in new (int?, int?)[] { (100, null), (null, 100), (100, 99), (0, 100), (100, 501) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ChooseAsync(null, from, to)).StatusCode);
        }

        Assert.Equal(new OwnNumbersInput(1200, 100, 100), (await GetAsync(http)).Goal!.Own);

        // Other answers are calculated again.
        (await ChangeAsync(http)).EnsureSuccessStatusCode();
        Assert.Equal(new OwnNumbersInput(null, null, null), (await GetAsync(http)).Goal!.Own);
    }

    [Fact]
    public async Task Saving_twice_at_once_gives_one_goal()
    {
        var http = app.SignedIn();
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SaveAsync(http)));
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
        var goals = await Task.WhenAll(answers.Select(answer => answer.Content.ReadFromJsonAsync<GoalDetails>(TestContext.Current.CancellationToken)));
        Assert.Single(goals.Distinct()); // Only the first one saved anything.
        Assert.Equal(goals[0], (await GetAsync(http)).Goal);
    }

    [Fact]
    public async Task Saving_again_after_a_lost_answer_changes_nothing()
    {
        var http = app.SignedIn();
        async Task<GoalDetails> SaveTwiceAsync(Func<Task<HttpResponseMessage>> save)
        {
            (await save()).EnsureSuccessStatusCode();
            var saved = (await GetAsync(http)).Goal!;
            var again = await save();
            Assert.Equal(HttpStatusCode.OK, again.StatusCode);
            Assert.Equal(saved, await again.Content.ReadFromJsonAsync<GoalDetails>(TestContext.Current.CancellationToken));
            Assert.Equal(saved, (await GetAsync(http)).Goal); // Also has the same version.
            return saved;
        }

        var added = await SaveTwiceAsync(() => SaveAsync(http));
        var changed = await SaveTwiceAsync(() => SaveAsync(http, ("weight", 170), ("agreedTo", null), ("updatedAtUtc", added.UpdatedAtUtc)));
        Assert.Equal(170, changed.Weight);
        var chosen = await SaveTwiceAsync(() => SaveNumbersAsync(http, changed.UpdatedAtUtc, 2000, 100, 150));
        Assert.Equal(new OwnNumbersInput(2000, 100, 150), chosen.Own);
    }

    [Fact]
    public async Task An_older_page_can_ask_for_the_calculated_numbers_that_are_already_there()
    {
        var http = app.SignedIn();
        (await SaveAsync(http)).EnsureSuccessStatusCode();
        var opened = (await GetAsync(http)).Goal!.UpdatedAtUtc;
        (await ChangeAsync(http, ("weight", 170))).EnsureSuccessStatusCode();
        var changed = (await GetAsync(http)).Goal;

        (await SaveNumbersAsync(http, opened, null)).EnsureSuccessStatusCode();
        Assert.Equal(changed, (await GetAsync(http)).Goal); // Keeps the other change.
    }

    public static TheoryData<string, object?> OtherAnswers => new()
    {
        { "kind", "LoseFatBuildMuscle" }, { "pace", "Standard" }, { "birthYear", 1990 }, { "height", 180 }, { "weight", 170 },
        { "inKilograms", true }, { "activity", "High" }, { "formula", "Average" },
    };

    [Theory]
    [MemberData(nameof(OtherAnswers))]
    public async Task An_older_page_with_any_other_answer_is_refused(string name, object? value)
    {
        var http = app.SignedIn();
        (await SaveAsync(http)).EnsureSuccessStatusCode();
        var opened = (await GetAsync(http)).Goal!.UpdatedAtUtc;
        (await ChangeAsync(http)).EnsureSuccessStatusCode(); // The same answers, but a newer version.
        var saved = (await GetAsync(http)).Goal;

        (string, JsonNode?)[] Other() => [("pace", name is "kind" ? null : "Gentle"), (name, JsonValue.Create(value))];
        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(http, Other())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(http, [.. Other(), ("agreedTo", null), ("updatedAtUtc", opened)])).StatusCode);
        Assert.Equal(saved, (await GetAsync(http)).Goal);
    }

    [Fact]
    public async Task An_older_page_cannot_undo_a_change()
    {
        var http = app.SignedIn();
        (await SaveAsync(http)).EnsureSuccessStatusCode();
        var opened = (await GetAsync(http)).Goal!.UpdatedAtUtc;
        (await SaveNumbersAsync(http, opened, 2000)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(http, ("agreedTo", null), ("updatedAtUtc", opened))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SaveNumbersAsync(http, opened, 1800)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SaveNumbersAsync(http, opened, 2000, 100, 150)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(http)).StatusCode); // A page for a new goal.
        Assert.Equal(2000, (await GetAsync(http)).Goal!.Own.Calories);
    }

    [Fact]
    public async Task People_only_reach_their_own()
    {
        var ada = app.SignedIn();
        (await SaveAsync(ada)).EnsureSuccessStatusCode();
        var grace = app.SignedIn();
        Assert.Null((await GetAsync(grace)).Goal);
        (await grace.PutAsJsonAsync($"{Address}/hidden", new { isHidden = true })).EnsureSuccessStatusCode();
        Assert.True((await GetAsync(grace)).IsHidden);
        Assert.Equal(HttpStatusCode.BadRequest, (await grace.PutAsJsonAsync($"{Address}/hidden", new { })).StatusCode);
        (await grace.DeleteAsync(Address)).EnsureSuccessStatusCode();
        var state = await GetAsync(ada);
        Assert.False(state.IsHidden);
        Assert.NotNull(state.Goal);

        var nobody = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.GetAsync(Address, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SaveAsync(nobody)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.DeleteAsync(Address, TestContext.Current.CancellationToken)).StatusCode);
    }
}
