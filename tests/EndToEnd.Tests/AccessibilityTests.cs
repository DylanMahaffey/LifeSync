using System.Globalization;
using LoginServer.Tests;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

/// <summary>Every page of every app, with its errors. Add each new page here.</summary>
public class AccessibilityTests(Apps apps)
{
    private static Task PressAsync(IPage page, string button) =>
        page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();

    private static Task HasHeadingAsync(IPage page, string name) =>
        Expect(page.GetByRole(AriaRole.Heading, new() { Name = name, Level = 1 })).ToBeVisibleAsync();

    [Theory]
    [InlineData("/account/login")]
    [InlineData("/account/register")]
    [InlineData("/account/forgot-password")]
    [InlineData("/account/check-email")]
    [InlineData("/account/confirm-email")]
    [InlineData("/account/reset-password")]
    [InlineData("/account/logout")]
    [InlineData("/error")]
    [InlineData("/no-such-page")]
    public async Task Login_pages_are_accessible(string path)
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.LoginUrl + path);
        await page.IsAccessibleAsync();
    }

    [Theory]
    [InlineData("/account/login", "Sign in")]
    [InlineData("/account/register", "Create account")]
    [InlineData("/account/forgot-password", "Email me a link")]
    [InlineData("/account/confirm-email", "Confirm email")]
    [InlineData("/account/reset-password", "Change password")]
    public async Task Empty_forms_show_accessible_errors(string path, string button)
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.LoginUrl + path);
        await PressAsync(page, button);
        await Expect(page.Locator(".field-validation-error").First).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
    }

    [Fact]
    public async Task Errors_about_a_whole_form_are_accessible()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync($"{apps.LoginUrl}/account/login");
        await Apps.SignInAsync(page, "nobody@example.test", "not the password");
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("don't match");
        await page.IsAccessibleAsync();
    }

    [Fact]
    public async Task Signed_in_pages_are_accessible()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.IsAccessibleAsync(); // Sign in, with a message.
        await Apps.SignInAsync(page, email);
        await HasHeadingAsync(page, "Your profile");
        await page.IsAccessibleAsync();
        await page.Locator("[name=DisplayName]").FillAsync("");
        await PressAsync(page, "Save profile");
        await page.IsAccessibleAsync();

        await page.GotoAsync($"{apps.LoginUrl}/account/change-password");
        await page.IsAccessibleAsync();
        await PressAsync(page, "Change password");
        await page.IsAccessibleAsync();
    }

    [Fact]
    public async Task The_username_page_is_accessible()
    {
        var page = await apps.NewPageAsync(phone: true);
        await page.GotoAsync($"{apps.LoginUrl}/account/register");
        await Apps.SignInAsync(page, await apps.FillInRegistrationAsync(page));
        await page.IsAccessibleAsync(); // The profile, without a username.
        await page.GetByRole(AriaRole.Link, new() { Name = "Choose a username" }).ClickAsync();
        await HasHeadingAsync(page, "Choose a username");
        await Apps.FitsPhoneAsync(page);
        await page.IsAccessibleAsync();

        await page.GetByLabel("Username").FillAsync("new");
        await PressAsync(page, "Save username");
        await Expect(page.GetByText("isn't available")).ToBeVisibleAsync();
        await Expect(page.GetByLabel("Username")).ToBeFocusedAsync();
        await page.IsAccessibleAsync();
    }

    [Fact]
    public async Task Two_step_pages_are_accessible()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await Apps.SignInAsync(page, email);
        await HasHeadingAsync(page, "Your profile");
        await page.GotoAsync($"{apps.LoginUrl}/account/mfa");
        await page.IsAccessibleAsync();
        await PressAsync(page, "Turn on two-step sign-in");
        await page.IsAccessibleAsync();

        var key = await page.Locator("#authenticator-key").InnerTextAsync();
        await page.Locator("[name=Code]").FillAsync(Totp.Code(key));
        await page.Locator("[name=Password]").FillAsync(Apps.Password);
        await PressAsync(page, "Turn on two-step sign-in");
        await Expect(page.Locator("#recovery-codes")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();

        var otherDevice = await apps.NewPageAsync();
        await otherDevice.GotoAsync($"{apps.LoginUrl}/account/login");
        await Apps.SignInAsync(otherDevice, email);
        await HasHeadingAsync(otherDevice, "Enter your code");
        await otherDevice.IsAccessibleAsync();
        await otherDevice.Locator("[name=Code]").FillAsync("not a code");
        await PressAsync(otherDevice, "Continue");
        await Expect(otherDevice.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await otherDevice.IsAccessibleAsync();
    }

    [Fact]
    public async Task Calendar_pages_are_accessible()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.CalendarUrl);
        await HasHeadingAsync(page, "LifeSync Calendar");
        await page.IsAccessibleAsync();

        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.CalendarUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await HasHeadingAsync(page, "Your week");
        await Expect(page.GetByText("Your workouts show here once you plan them")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Next week" }).ClickAsync();
        await Expect(page.Locator("h1")).ToContainTextAsync("Week of");
        await Expect(page.GetByText("Your workouts show here once you plan them")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();

        // CalendarTests.cs checks it with a connection, and after a failure.
        await page.GotoAsync($"{apps.CalendarUrl}/google");
        await HasHeadingAsync(page, "Google Calendar");
        await page.IsAccessibleAsync();
    }

    [Fact]
    public async Task Workout_pages_are_accessible()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.WorkoutsUrl);
        await HasHeadingAsync(page, "LifeSync Workouts");
        await page.IsAccessibleAsync();

        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.WorkoutsUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await HasHeadingAsync(page, "Your workouts");
        await page.IsAccessibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Set up your program" }).ClickAsync();
        await HasHeadingAsync(page, "My program");
        await page.IsAccessibleAsync(); // Without day templates.
        await page.GetByRole(AriaRole.Link, new() { Name = "Create a day template" }).ClickAsync();
        await HasHeadingAsync(page, "Create a day template");
        await page.IsAccessibleAsync();
        await page.GetByLabel("Movement 1").FillAsync("bench press");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(page.GetByRole(AriaRole.Option, new() { Selected = true })).ToBeVisibleAsync();
        await page.IsAccessibleAsync(); // With suggestions.
        await page.GetByLabel("Movement 1").FillAsync("");
        await PressAsync(page, "Save day template");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(2);
        await page.IsAccessibleAsync();
        await page.GetByLabel("Title").FillAsync("Push A");
        await page.GetByLabel("Movement 1").FillAsync("Bench Press");
        await page.Keyboard.PressAsync("Tab"); // Closes the suggestions, which cover the button.
        await PressAsync(page, "Save day template");
        await HasHeadingAsync(page, "My program"); // With a day template in the list.
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Edit Push A" }).ClickAsync();
        await HasHeadingAsync(page, "Edit Push A");
        await PressAsync(page, "Add a movement");
        await page.GetByLabel("Movement 2", new() { Exact = true }).FillAsync("Dips");
        await page.Keyboard.PressAsync("Enter"); // Adds another one.
        await page.IsAccessibleAsync(); // With every button for a movement.
        await page.RouteAsync("**/api/days/*", route => route.FulfillAsync(new() { Status = 500 }));
        await PressAsync(page, "Save day template");
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("wasn't saved");
        await page.IsAccessibleAsync();
        await page.UnrouteAsync("**/api/days/*");
        await PressAsync(page, "Save day template");
        await HasHeadingAsync(page, "My program");

        foreach (var (link, heading) in new[]
        {
            ("Edit Push A", "Edit Push A"),
            ("Create a day template", "Create a day template"),
            ("Delete Push A", "Delete Push A?"),
        })
        {
            await page.GetByRole(AriaRole.Link, new() { Name = link }).ClickAsync();
            await HasHeadingAsync(page, heading);
            await page.IsAccessibleAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
            await HasHeadingAsync(page, "My program");
        }

        await page.RouteAsync("**/api/program/weeks/**", route => route.FulfillAsync(new() { Status = 500 }));
        await page.GetByLabel("Monday", new() { Exact = true }).FocusAsync(); // As for a person. Choosing doesn't do this by itself.
        await page.GetByLabel("Monday", new() { Exact = true }).SelectOptionAsync("Push A");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(1);
        await page.IsAccessibleAsync();
        await page.UnrouteAsync("**/api/program/weeks/**");
        await Apps.FillWeekAsync(page, "Push A");
        await PressAsync(page, "Add a week");
        await HasHeadingAsync(page, "My program: week 2");
        await page.IsAccessibleAsync(); // With every button and link for a week.
        await page.GetByRole(AriaRole.Link, new() { Name = "Delete week 2" }).ClickAsync();
        await HasHeadingAsync(page, "Delete week 2?");
        await page.IsAccessibleAsync();
        await PressAsync(page, "Delete week");
        await HasHeadingAsync(page, "My program");

        await page.GetByRole(AriaRole.Link, new() { Name = "All programs" }).ClickAsync();
        await HasHeadingAsync(page, "All programs");
        await page.GetByRole(AriaRole.Link, new() { Name = "Create a program" }).ClickAsync();
        await HasHeadingAsync(page, "Create a program");
        await PressAsync(page, "Save program");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(1);
        await page.IsAccessibleAsync();
        await page.GetByLabel("Name").FillAsync("Cut");
        await PressAsync(page, "Save program");
        await HasHeadingAsync(page, "Cut");
        await page.IsAccessibleAsync(); // With the button to switch.
        await page.GetByRole(AriaRole.Link, new() { Name = "All programs" }).ClickAsync();
        await HasHeadingAsync(page, "All programs");
        await page.IsAccessibleAsync(); // With every link for a program.
        foreach (var (link, heading) in new[] { ("Rename Cut", "Rename Cut"), ("Delete Cut", "Delete Cut?") })
        {
            await page.GetByRole(AriaRole.Link, new() { Name = link }).ClickAsync();
            await HasHeadingAsync(page, heading);
            await page.IsAccessibleAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
            await HasHeadingAsync(page, "All programs");
        }

        await page.GetByRole(AriaRole.Link, new() { Name = "My program", Exact = true }).ClickAsync();
        await HasHeadingAsync(page, "My program");

        await page.GetByRole(AriaRole.Link, new() { Name = "Set the numbers for Monday" }).ClickAsync();
        await HasHeadingAsync(page, "Monday: Push A");
        await page.IsAccessibleAsync();
        await PressAsync(page, "Time instead of reps for Dips");
        await PressAsync(page, "Different for each set of Bench Press");
        await PressAsync(page, "Add a set of Bench Press");
        await page.GetByLabel("Set 1: weight (lb)").FillAsync("heavy");
        await PressAsync(page, "Save numbers");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(1);
        await page.IsAccessibleAsync(); // With every button and an error.
        await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
        await HasHeadingAsync(page, "My program");
        await page.GetByRole(AriaRole.Link, new() { Name = "Delete Push A" }).ClickAsync();
        await HasHeadingAsync(page, "Delete Push A?");
        await page.IsAccessibleAsync(); // With the warning about the week.
        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await HasHeadingAsync(page, "Your workouts");
        await Expect(page.Locator("[aria-current=date] ol")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await PressAsync(page, "Next day");
        await page.IsAccessibleAsync(); // With another card in the center.
        await page.Locator(".carousel li:not([inert])").GetByRole(AriaRole.Link, new() { Name = "Change this day" }).ClickAsync();
        await HasHeadingAsync(page, $"Change {DateTime.Today.AddDays(1):dddd, MMMM d, yyyy}");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
        await HasHeadingAsync(page, "Your workouts");
        await page.GetByRole(AriaRole.Link, new() { Name = "View whole week" }).ClickAsync();
        await HasHeadingAsync(page, "This week");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Back to today" }).ClickAsync();
        await HasHeadingAsync(page, "Your workouts");

        await page.Locator("[aria-current=date]").GetByRole(AriaRole.Link, new() { Name = "Log session" }).ClickAsync();
        await HasHeadingAsync(page, "Log a finished workout");
        await PressAsync(page, "Didn't do it: Dips");
        await page.IsAccessibleAsync(); // With fields for one movement, and words for the other.
        await PressAsync(page, "Add a set of Bench Press");
        await PressAsync(page, "Save workout");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(2);
        await page.IsAccessibleAsync();
        await PressAsync(page, "Choose another workout");
        await PressAsync(page, "Swap Bench Press");
        await PressAsync(page, "Add a movement");
        await PressAsync(page, "Save workout");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(5);
        await page.IsAccessibleAsync(); // With every field and button.
        await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
        await HasHeadingAsync(page, "Your workouts");
        await page.GetByRole(AriaRole.Link, new() { Name = "Start a different session" }).ClickAsync();
        await HasHeadingAsync(page, "Begin a workout");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
        await HasHeadingAsync(page, "Your workouts");

        await page.GotoAsync($"{apps.WorkoutsUrl}/program");
        await page.GetByRole(AriaRole.Link, new() { Name = $"Set the numbers for {DateTime.Today.DayOfWeek}" }).ClickAsync();
        await page.GetByLabel("Sets").First.FillAsync("1");
        await page.GetByLabel("Reps from").First.FillAsync("8");
        await page.GetByLabel("Reps to").First.FillAsync("12");
        await page.GetByLabel("Weight (lb)").First.FillAsync("135");
        await PressAsync(page, "Save numbers");
        await HasHeadingAsync(page, "My program");
        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await PressAsync(page, "Start session");
        await HasHeadingAsync(page, "Push A");
        await Expect(page.GetByText("Set 1 of 1: aim for 8-12 reps at 135 lb")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await PressAsync(page, "Swap movement");
        await PressAsync(page, "Swap movement");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(1);
        await page.IsAccessibleAsync();
        await PressAsync(page, "Cancel");
        await page.GetByLabel("Reps", new() { Exact = true }).FillAsync("");
        await PressAsync(page, "Set 1 done");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(1);
        await page.IsAccessibleAsync();
        await PressAsync(page, "Finish workout");
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Log at least one set first.");
        await page.IsAccessibleAsync();
        await page.GetByLabel("Reps", new() { Exact = true }).FillAsync("8");
        await PressAsync(page, "Set 1 done");
        await Expect(page.GetByText("You've done every set you planned.")).ToBeVisibleAsync();
        await page.IsAccessibleAsync(); // With the fields closed.
        await PressAsync(page, "Change next movement");
        await Expect(page.GetByLabel("Movement instead of Dips")).ToBeFocusedAsync();
        await page.IsAccessibleAsync();
        await PressAsync(page, "Cancel");
        await PressAsync(page, "Next movement");
        await Expect(page.GetByText("No sets or reps planned")).ToBeVisibleAsync();
        await page.IsAccessibleAsync(); // With the link to the program.
        await PressAsync(page, "Bench Press: 1 of 1 set");
        await PressAsync(page, "Add another set");
        await Expect(page.GetByText("Extra set, set 2")).ToBeVisibleAsync();
        await page.IsAccessibleAsync(); // With every button.
        await PressAsync(page, "Finish workout");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Change workout" })).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        foreach (var (link, heading) in new[] { ("Change workout", "Change Push A"), ("Delete workout", "Delete Push A?") })
        {
            await page.GetByRole(AriaRole.Link, new() { Name = link }).ClickAsync();
            await HasHeadingAsync(page, heading);
            await page.IsAccessibleAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
            await HasHeadingAsync(page, "Push A");
        }

        await page.GetByRole(AriaRole.Link, new() { Name = "Past workouts" }).ClickAsync();
        await HasHeadingAsync(page, "Past workouts");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await HasHeadingAsync(page, "Your workouts"); // With today's workout done.
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your progress: Bench Press" })).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "All movements" }).ClickAsync();
        await HasHeadingAsync(page, "Your progress");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Bench Press" }).ClickAsync();
        await HasHeadingAsync(page, "Bench Press");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await HasHeadingAsync(page, "Your workouts");

        // With the question about a goal on the start page, which was checked above.
        await page.GetByRole(AriaRole.Link, new() { Name = "Lose weight" }).ClickAsync();
        await HasHeadingAsync(page, "Set a goal");
        await PressAsync(page, "Save goal");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(7);
        await page.IsAccessibleAsync(); // With every field and error.
        await Apps.FillInGoalAsync(page);
        await PressAsync(page, "Save goal");
        await HasHeadingAsync(page, "Your goal: Lose weight");
        await page.IsAccessibleAsync();
        foreach (var (link, heading) in new[]
        {
            ("Change the numbers", "Change your numbers"),
            ("Change your goal", "Change your goal"),
            ("Delete your goal", "Delete your goal?"),
        })
        {
            await page.GetByRole(AriaRole.Link, new() { Name = link }).ClickAsync();
            await HasHeadingAsync(page, heading);
            await page.IsAccessibleAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
            await HasHeadingAsync(page, "Your goal: Lose weight");
        }

        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await HasHeadingAsync(page, "Your workouts"); // With the numbers of the goal, and a field for today's weight.
        await PressAsync(page, "Save weight");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(1);
        await page.IsAccessibleAsync();
        await page.GetByLabel("Weight today (lb)").FillAsync("176");
        await PressAsync(page, "Save weight");
        await Expect(page.GetByText("Today: 176 lb.")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "All weights" }).ClickAsync();
        await HasHeadingAsync(page, "Your weight");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { NameRegex = new("^Delete ") }).ClickAsync();
        await HasHeadingAsync(page, $"Delete the weight of {DateTime.Today.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}?");
        await page.IsAccessibleAsync();
        await PressAsync(page, "Delete weight");
        await HasHeadingAsync(page, "Your weight");
        await page.GetByRole(AriaRole.Link, new() { Name = "Stop and delete all weights" }).ClickAsync();
        await HasHeadingAsync(page, "Delete all your weights?");
        await page.IsAccessibleAsync();
        await PressAsync(page, "Delete weights");
        await page.GetByRole(AriaRole.Link, new() { Name = "Track your weight" }).ClickAsync();
        await HasHeadingAsync(page, "Track your weight");
        await PressAsync(page, "Save weight");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(2);
        await page.IsAccessibleAsync(); // With the agreement and errors.

        // Someone who just finished a program.
        page = await apps.NewPageAsync();
        await apps.SignInWithFullWeekAsync(page);
        await apps.LogTwoRoundsAsync(page, "Test Dips");
        await page.GotoAsync(apps.WorkoutsUrl);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "12 sessions without a log" })).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Fill them in" }).ClickAsync();
        await HasHeadingAsync(page, $"Missed session: {DateTime.Today.AddDays(-13).ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture)}");
        await page.IsAccessibleAsync();
        await page.RouteAsync("**/api/program/skipped", route => route.FulfillAsync(new() { Status = 500 }));
        await PressAsync(page, "Skip");
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Nothing was skipped.");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Finish later" }).ClickAsync();
        await HasHeadingAsync(page, "Your workouts"); // Both pages have a button to skip all.
        await PressAsync(page, "Skip all");
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Nothing was skipped.");
        await page.IsAccessibleAsync();
        await page.UnrouteAsync("**/api/program/skipped");
        await PressAsync(page, "Skip all");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await PressAsync(page, "See suggestions");
        await HasHeadingAsync(page, "My program");
        await Expect(page.Locator(".suggestion")).ToHaveCountAsync(2); // One of each kind.
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = $"Set the numbers for {DateTime.Today.DayOfWeek}" }).ClickAsync();
        await HasHeadingAsync(page, $"{DateTime.Today.DayOfWeek}: Push A");
        await Expect(page.Locator(".suggestion")).ToHaveCountAsync(2);
        await page.IsAccessibleAsync();
        await page.GotoAsync($"{apps.WorkoutsUrl}/missed");
        await HasHeadingAsync(page, "No missed sessions");
        await page.IsAccessibleAsync();
    }

    [Fact]
    public async Task Recipe_pages_are_accessible()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.RecipesUrl);
        await HasHeadingAsync(page, "LifeSync Recipes");
        await page.IsAccessibleAsync();
        await page.GotoAsync($"{apps.RecipesUrl}/no-such-page");
        await HasHeadingAsync(page, "Page not found");
        await page.IsAccessibleAsync();

        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.RecipesUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await HasHeadingAsync(page, "Your recipes");
        await page.IsAccessibleAsync();

        await Apps.AddRecipeAsync(page, "Tomato sauce", amount: "3", servings: "4");
        await page.IsAccessibleAsync();
        await PressAsync(page, "Scale this recipe");
        await page.GetByLabel("How many people").FillAsync("6");
        await PressAsync(page, "Scale");
        await Expect(page.GetByText("Showing amounts for 6 people.")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await page.GetByLabel("How many people").FillAsync("none");
        await PressAsync(page, "Scale");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(1);
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Edit recipe" }).ClickAsync();
        await HasHeadingAsync(page, "Edit Tomato sauce");
        await page.GetByLabel("Name").FillAsync("tom");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(page.GetByRole(AriaRole.Option, new() { Name = "Tomatoes", Selected = true })).ToBeVisibleAsync();
        await page.IsAccessibleAsync(); // With suggestions.
        await PressAsync(page, "Add macros");
        await page.GetByLabel("Food").PressAsync("ArrowDown");
        await Expect(page.GetByText("Pick the closest match.")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.IsAccessibleAsync(); // With foods to pick from.
        await page.GetByLabel("Food").PressAsync("ArrowDown"); // Again, because the check moves focus.
        await page.GetByRole(AriaRole.Listbox, new() { Name = "Suggestions" }).GetByRole(AriaRole.Option).First.ClickAsync();
        await Expect(page.GetByLabel("Total weight (g)")).ToBeVisibleAsync();
        await PressAsync(page, "Save recipe");
        await Expect(page.GetByLabel("Total weight (g)")).ToBeFocusedAsync();
        await page.IsAccessibleAsync(); // With a weight that is missing.
        await page.GetByLabel("Where they come from").SelectOptionAsync("typed");
        foreach (var macro in new[] { "Calories", "Protein (g)", "Carbs (g)", "Fat (g)" })
        {
            await page.GetByLabel(macro).FillAsync("10");
        }

        await page.IsAccessibleAsync(); // With macros.
        await PressAsync(page, "Save recipe");
        await HasHeadingAsync(page, "Tomato sauce");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Macros per serving" })).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Delete recipe" }).ClickAsync();
        await HasHeadingAsync(page, "Delete Tomato sauce?");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
        await HasHeadingAsync(page, "Tomato sauce");
        await page.GetByRole(AriaRole.Link, new() { Name = "Back to your recipes" }).ClickAsync();
        await HasHeadingAsync(page, "Your recipes"); // With a recipe in the list.
        await page.IsAccessibleAsync();
        await page.GetByLabel("Ingredient").FillAsync("shrimp");
        await PressAsync(page, "Search");
        await Expect(page.GetByText("No recipes match your search.")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();

        await page.GotoAsync($"{apps.RecipesUrl}/meals");
        await HasHeadingAsync(page, "This week's meals");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = $"Add a meal on {DateTime.Today.DayOfWeek}" }).ClickAsync();
        await HasHeadingAsync(page, $"Add a meal for {DateTime.Today.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture)}");
        await page.IsAccessibleAsync();
        await PressAsync(page, "Add a time");
        await PressAsync(page, "Save meal");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(2);
        await page.IsAccessibleAsync();
        await page.GetByLabel("Time").FillAsync("18:30");
        await page.GetByLabel("Meal", new() { Exact = true }).FillAsync("tom");
        await page.GetByRole(AriaRole.Option, new() { Name = "Tomato sauce" }).ClickAsync();
        await Expect(page.GetByText("Links to your recipe")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await PressAsync(page, "Save meal");
        await HasHeadingAsync(page, "This week's meals");
        await page.IsAccessibleAsync(); // With a meal.
        await page.GetByRole(AriaRole.Link, new() { Name = "Change Tomato sauce" }).ClickAsync();
        await HasHeadingAsync(page, "Change the meal for");
        await page.IsAccessibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Delete meal" }).ClickAsync();
        await HasHeadingAsync(page, "Delete Tomato sauce?");
        await page.IsAccessibleAsync();
        await page.GotoAsync($"{apps.RecipesUrl}/meals/next");
        await HasHeadingAsync(page, "Next week's meals");
        await page.IsAccessibleAsync();

        await page.GotoAsync($"{apps.RecipesUrl}/no-such-page");
        await HasHeadingAsync(page, "Page not found");
        await page.IsAccessibleAsync();

        await page.GotoAsync(apps.RecipesUrl);
        await page.RouteAsync("**/api/me", route => route.FulfillAsync(new() { Status = 500 }));
        await page.ReloadAsync();
        await Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
    }

    [Fact]
    public async Task Links_between_recipes_are_accessible()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.RecipesUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await Apps.AddRecipeAsync(page, "Pizza dough");
        await page.GetByRole(AriaRole.Link, new() { Name = "Back to your recipes" }).ClickAsync();
        await Apps.AddRecipeAsync(page, "Pizza");
        await page.GetByRole(AriaRole.Link, new() { Name = "Edit recipe" }).ClickAsync();
        await HasHeadingAsync(page, "Edit Pizza");
        await page.GetByLabel("Name").FillAsync("dough");
        await page.GetByRole(AriaRole.Option, new() { Name = "Pizza dough (your recipe)" }).ClickAsync();
        await Expect(page.GetByText("Links to your recipe Pizza dough")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
        await page.GetByLabel("Servings").FillAsync("2");
        await PressAsync(page, "Add macros");
        await PressAsync(page, "Save recipe");
        await Expect(page.GetByLabel("Servings of Pizza dough")).ToBeFocusedAsync();
        await page.IsAccessibleAsync(); // With servings that are missing.
        await page.GetByLabel("Servings of Pizza dough").FillAsync("1");
        await PressAsync(page, "Save recipe");
        await HasHeadingAsync(page, "Pizza");
        await Expect(page.GetByText("They can't be calculated")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Pizza dough" }).ClickAsync();
        await HasHeadingAsync(page, "Pizza dough");
        await page.GetByRole(AriaRole.Link, new() { Name = "Delete recipe" }).ClickAsync();
        await HasHeadingAsync(page, "Delete Pizza dough?");
        await Expect(page.GetByText("1 of your recipes uses it as an ingredient.")).ToBeVisibleAsync();
        await page.IsAccessibleAsync();
    }

    [Fact]
    public async Task The_recipe_form_and_its_errors_are_accessible()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.RecipesUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await page.GetByRole(AriaRole.Link, new() { Name = "Add a recipe" }).ClickAsync();
        await HasHeadingAsync(page, "Add a recipe");
        await page.IsAccessibleAsync();

        await page.GetByLabel("Tags").FillAsync("Weeknight");
        await page.Keyboard.PressAsync("Enter");
        await page.GetByLabel("Tags").FillAsync("an");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(page.GetByRole(AriaRole.Option, new() { Name = "African", Selected = true })).ToBeVisibleAsync();
        await page.IsAccessibleAsync(); // With a chosen tag and suggestions.

        await page.GetByLabel("Amount", new() { Exact = true }).FillAsync("some");
        await PressAsync(page, "Save recipe");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(3);
        await page.IsAccessibleAsync();

        await page.GetByLabel("Title").FillAsync("Soup");
        await PressAsync(page, "Add a description");
        await PressAsync(page, "More options for ingredient 1");
        await page.GetByLabel("Amount type").SelectOptionAsync("described");
        await PressAsync(page, "Save recipe");
        await Expect(page.GetByLabel("Amount in words")).ToBeFocusedAsync();
        await page.IsAccessibleAsync();
        await page.GetByLabel("Amount in words").FillAsync("a pot");
        await page.GetByLabel("Name").FillAsync("Stock");
        await PressAsync(page, "Add macros");
        await PressAsync(page, "Save recipe");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(2); // The servings and the food.
        await page.IsAccessibleAsync();
        await PressAsync(page, "Copy from its label for ingredient 1");
        await PressAsync(page, "Save recipe");
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(7); // The servings, the label and the weight.
        await page.IsAccessibleAsync();
        await page.GetByLabel("Where they come from").SelectOptionAsync("typed");
        await PressAsync(page, "Save recipe");
        await Expect(page.GetByLabel("Servings")).ToBeFocusedAsync();
        await Expect(page.Locator(".field-validation-error")).ToHaveCountAsync(5);
        await page.IsAccessibleAsync();
        await PressAsync(page, "Remove macros");
        await page.RouteAsync("**/api/recipes", route => route.FulfillAsync(new() { Status = 500 }));
        await PressAsync(page, "Save recipe");
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("wasn't saved");
        await page.IsAccessibleAsync();
    }

    [Fact]
    public async Task Sample_app_pages_are_accessible()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.SampleUrl);
        await page.IsAccessibleAsync();
        Assert.Equal(404, (await page.GotoAsync($"{apps.SampleUrl}/no-such-page"))!.Status);
        await page.IsAccessibleAsync();

        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.SampleUrl}/me");
        await Apps.SignInAsync(page, email);
        await HasHeadingAsync(page, "My details");
        await page.IsAccessibleAsync();
        await page.GotoAsync(apps.SampleUrl);
        await page.IsAccessibleAsync();
    }
}
