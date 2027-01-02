using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

/// <summary>
/// Loses the server's answer after something was saved, as a bad connection does. Saving again must not add it twice, and
/// must keep what was corrected in between. Add everything here that people can add.
/// </summary>
public class LostAnswerTests(Apps apps)
{
    private static Task PressAsync(IPage page, string button) =>
        page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();

    private static ILocator Heading(IPage page, string name) => page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true });

    /// <summary>Presses the button and loses the answer. The page then says that nothing was saved.</summary>
    private static async Task LoseAnswerAsync(IPage page, string address, string button)
    {
        await page.RouteAsync(address, async route =>
        {
            var answer = await route.FetchAsync();
            Assert.True(answer.Ok, $"{address}: {answer.Status}");
            await route.AbortAsync();
        });
        await PressAsync(page, button);
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("wasn't saved, because the server can't be reached");
        await page.UnrouteAsync(address);
    }

    [Fact]
    public async Task Workout_plans_and_logs_are_not_added_twice()
    {
        var page = await apps.NewPageAsync();
        await apps.SignInToWorkoutsAsync(page);

        await page.GotoAsync($"{apps.WorkoutsUrl}/days/new");
        await page.GetByLabel("Title").FillAsync("Psuh");
        await page.GetByLabel("Movement 1", new() { Exact = true }).FillAsync("Test Press");
        await page.Keyboard.PressAsync("Escape"); // Closes the suggestions.
        await LoseAnswerAsync(page, "**/api/days", "Save day template");
        await page.GetByLabel("Title").FillAsync("Push");
        await PressAsync(page, "Save day template");
        await Expect(Heading(page, "My program")).ToBeVisibleAsync();
        await Expect(page.GetByLabel("Monday", new() { Exact = true }).Locator("option")).ToHaveTextAsync(["Rest", "Push"]);

        await Apps.FillWeekAsync(page, "Push");
        await LoseAnswerAsync(page, "**/api/program/weeks", "Add a week");
        await PressAsync(page, "Add a week");
        await Expect(Heading(page, "My program: week 2")).ToBeVisibleAsync();
        await Expect(Heading(page, "Week 2 of 2")).ToBeVisibleAsync();

        await page.GotoAsync($"{apps.WorkoutsUrl}/programs/new");
        await page.GetByLabel("Name").FillAsync("Cot");
        await LoseAnswerAsync(page, "**/api/programs", "Save program");
        await page.GetByLabel("Name").FillAsync("Cut");
        await PressAsync(page, "Save program");
        await Expect(Heading(page, "Cut")).ToBeVisibleAsync();
        await page.GotoAsync($"{apps.WorkoutsUrl}/programs");
        await Expect(page.Locator("main li h2")).ToHaveTextAsync(["My program", "Cut"]);

        await page.GotoAsync($"{apps.WorkoutsUrl}/workouts/new");
        await page.GetByLabel("Set 1: reps").FillAsync("5");
        await LoseAnswerAsync(page, "**/api/workouts", "Save workout");
        await page.GetByLabel("Set 1: reps").FillAsync("6");
        await PressAsync(page, "Save workout");
        await Expect(page.GetByText("Test Press: 1 set of 6")).ToBeVisibleAsync();
        await page.GotoAsync($"{apps.WorkoutsUrl}/workouts");
        await Expect(page.Locator(".cards > li")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task Workout_sets_and_weights_are_not_added_twice()
    {
        var page = await apps.NewPageAsync();
        await apps.SignInWithFullWeekAsync(page);
        await page.GotoAsync(apps.WorkoutsUrl);
        await LoseAnswerAsync(page, "**/api/workouts", "Start session");
        await PressAsync(page, "Start session");
        await page.GetByLabel("Reps", new() { Exact = true }).FillAsync("8");
        await LoseAnswerAsync(page, "**/api/workouts/*", "Set 1 done");
        await PressAsync(page, "Set 1 done");
        await Expect(page.GetByText("Done: 1 set of 8")).ToBeVisibleAsync();
        await PressAsync(page, "Finish workout");
        await Expect(page.GetByText("Test Press: 1 set of 8")).ToBeVisibleAsync();
        await page.GotoAsync($"{apps.WorkoutsUrl}/workouts");
        await Expect(page.Locator(".cards > li")).ToHaveCountAsync(1);

        await page.GotoAsync($"{apps.WorkoutsUrl}/weight");
        await page.GetByLabel("Weight (lb)").FillAsync("187");
        await page.GetByLabel("I agree").CheckAsync();
        await LoseAnswerAsync(page, "**/api/weights", "Save weight");
        await page.GetByLabel("Weight (lb)").FillAsync("178");
        await PressAsync(page, "Save weight");
        await Expect(page.GetByText("Saved for")).ToBeVisibleAsync();
        await Expect(page.GetByText("178 lb").First).ToBeVisibleAsync();
        await Expect(page.GetByText("187 lb")).ToBeHiddenAsync();
    }

    /// <summary>There is only ever one goal, so this checks that saving it again isn't mistaken for a change somewhere else.</summary>
    [Fact]
    public async Task Workout_goals_can_be_saved_again()
    {
        var page = await apps.NewPageAsync();
        await apps.SignInToWorkoutsAsync(page);
        await page.GotoAsync($"{apps.WorkoutsUrl}/goal/edit?goal=LoseWeight");
        await Apps.FillInGoalAsync(page);
        await LoseAnswerAsync(page, "**/api/goal", "Save goal");
        await PressAsync(page, "Save goal");
        await Expect(Heading(page, "Your goal: Lose weight")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Change your goal" }).ClickAsync();
        await page.GetByLabel("Goal", new() { Exact = true }).SelectOptionAsync("BuildMuscle");
        await page.GetByLabel("I'm 18 or older").CheckAsync();
        await LoseAnswerAsync(page, "**/api/goal", "Save goal");
        await PressAsync(page, "Save goal");
        await Expect(Heading(page, "Your goal: Build muscle")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Change the numbers" }).ClickAsync();
        await page.GetByLabel("Calories a day").FillAsync("2000");
        await LoseAnswerAsync(page, "**/api/goal/numbers", "Save numbers");
        await PressAsync(page, "Save numbers");
        await Expect(Heading(page, "2,000 calories a day")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Recipes_are_not_added_twice()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.RecipesUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await page.GetByRole(AriaRole.Link, new() { Name = "Add a recipe" }).ClickAsync();
        await Expect(Heading(page, "Add a recipe")).ToBeVisibleAsync();
        await page.GetByLabel("Title").FillAsync("Suop");
        await LoseAnswerAsync(page, "**/api/recipes", "Save recipe");
        await page.GetByLabel("Title").FillAsync("Soup");
        await PressAsync(page, "Save recipe");
        await Expect(Heading(page, "Soup")).ToBeVisibleAsync();

        await page.GotoAsync(apps.RecipesUrl);
        await Expect(page.Locator("main li h2")).ToHaveTextAsync(["Soup"]);

        await page.GotoAsync($"{apps.RecipesUrl}/meals/{DateTime.Today:yyyy-MM-dd}/new");
        await page.GetByLabel("Meal", new() { Exact = true }).FillAsync("Leftovres");
        await LoseAnswerAsync(page, "**/api/meals", "Save meal");
        await page.GetByLabel("Meal", new() { Exact = true }).FillAsync("Leftovers");
        await PressAsync(page, "Save meal");
        await Expect(Heading(page, "This week's meals")).ToBeVisibleAsync();
        await Expect(page.Locator(".meal .summary")).ToHaveTextAsync(["Leftovers"]);
    }
}
