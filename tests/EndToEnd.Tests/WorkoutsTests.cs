using System.Globalization;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

public class WorkoutsTests(Apps apps)
{
    private static ILocator SignInLink(IPage page) => page.GetByRole(AriaRole.Link, new() { Name = "Sign in" });
    private static ILocator Dashboard(IPage page) => page.GetByRole(AriaRole.Heading, new() { Name = "Your workouts" });
    private static ILocator Center(IPage page) => page.Locator(".carousel > ol > li:not([inert])");

    /// <summary>
    /// Waits until a card is in the middle of the screen, and the only one that can be used. The cards must have stopped too:
    /// an arrow key that is pressed in the last moment of a move only finishes that move.
    /// </summary>
    private static async Task IsCenteredAsync(IPage page, ILocator card)
    {
        await Expect(Center(page)).ToHaveCountAsync(1);
        await Expect(card).Not.ToHaveAttributeAsync("inert", "");
        await page.EvaluateAsync("() => { delete window.lastLeft; }"); // Every card stops at the same place.
        await page.WaitForFunctionAsync("""
            () => {
                const { left, right } = document.querySelector(".carousel > ol > li:not([inert])").getBoundingClientRect();
                const hasStopped = window.lastLeft === left;
                window.lastLeft = left;
                return hasStopped && Math.abs((left + right) / 2 - document.documentElement.clientWidth / 2) < 2;
            }
            """, null, new() { PollingInterval = 100 });
    }

    [Fact]
    public async Task Someone_can_sign_in_and_out_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync(apps.WorkoutsUrl);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "LifeSync Workouts" })).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);

        await SignInLink(page).ClickAsync();
        await Apps.SignInAsync(page, email);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync($"{apps.WorkoutsUrl}/");
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(SignInLink(page)).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync($"{apps.WorkoutsUrl}/");
    }

    [Fact]
    public async Task Creating_an_account_leads_back_to_the_app()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.WorkoutsUrl);
        await page.GetByRole(AriaRole.Link, new() { Name = "Create an account" }).ClickAsync();
        var email = await apps.FillInRegistrationAsync(page);
        await Apps.SignInAsync(page, email);
        await page.GetByLabel("Username").FillAsync(Apps.NewUsername());
        await page.GetByRole(AriaRole.Button, new() { Name = "Save username" }).ClickAsync();
        await Expect(Dashboard(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_signed_in_to_the_recipe_app_enters_without_a_password()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.RecipesUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your recipes" })).ToBeVisibleAsync();

        await page.GotoAsync(apps.WorkoutsUrl);
        await SignInLink(page).ClickAsync();
        await Expect(Dashboard(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_can_build_day_templates_and_a_week_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.WorkoutsUrl}/sign-in");
        await Apps.SignInAsync(page, email);

        await page.GetByRole(AriaRole.Link, new() { Name = "Set up your program" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Create a day template" }).ClickAsync();
        await page.GetByLabel("Title").FillAsync("Push A");
        await page.GetByLabel("Movement 1", new() { Exact = true }).FillAsync("dumbbell bench press");
        await page.GetByRole(AriaRole.Option, new() { Name = "Dumbbell Bench Press", Exact = true }).ClickAsync();
        await PressAsync(page, "Add a movement");
        await page.Keyboard.TypeAsync("Bulgarian split squat"); // Not in the app's list.
        await PressAsync(page, "Move up movement 2");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Move down movement 1" })).ToBeFocusedAsync();
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Save day template");
        await Expect(Movements(page, "Push A")).ToHaveTextAsync(["Bulgarian split squat", "Dumbbell Bench Press"]);
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Create a day template" }).ClickAsync();
        await page.GetByLabel("Copy from another day").SelectOptionAsync("Push A");
        await Apps.FitsPhoneAsync(page);
        await page.GetByLabel("Title").FillAsync("Push B");
        await page.GetByLabel("Movement 2", new() { Exact = true }).FillAsync("bulgarian");
        await page.GetByRole(AriaRole.Option, new() { Name = "Bulgarian split squat" }).ClickAsync(); // Suggested now.
        await PressAsync(page, "Remove movement 1");
        await PressAsync(page, "Save day template");
        await Expect(Movements(page, "Push B")).ToHaveTextAsync(["Bulgarian split squat"]);
        await Expect(Movements(page, "Push A")).ToHaveCountAsync(2); // The original stays as it was.

        await page.GetByRole(AriaRole.Link, new() { Name = "Edit Push A" }).ClickAsync();
        await page.GetByLabel("Title").FillAsync("Push day");
        await PressAsync(page, "Save day template");
        await Expect(Movements(page, "Push day")).ToHaveCountAsync(2);

        await Apps.FillWeekAsync(page, "Push day");
        await Apps.FitsPhoneAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await Expect(Center(page).Locator(".summary")).ToHaveTextAsync("Push day");
        await Expect(page.Locator("[aria-current=date] ol > li")).ToHaveTextAsync(["Bulgarian split squat", "Dumbbell Bench Press"]);
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Change your program" }).ClickAsync();
        foreach (var weekday in Apps.Weekdays)
        {
            await page.GetByRole(AriaRole.Link, new() { Name = $"Set the numbers for {weekday}" }).ClickAsync();
            await page.GetByLabel("Sets").First.FillAsync("3");
            await page.GetByLabel("Reps from").First.FillAsync("8");
            await page.GetByLabel("Reps to").First.FillAsync("12");
            await page.GetByLabel("Weight (lb)").First.FillAsync("62.5");
            await Apps.FitsPhoneAsync(page);
            await PressAsync(page, "Save numbers");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "My program" })).ToBeVisibleAsync();
        }

        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await Expect(page.Locator("[aria-current=date] ol > li")).ToHaveTextAsync(["Bulgarian split squat: 3 sets of 8-12 at 62.5 lb", "Dumbbell Bench Press"]);
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Change your program" }).ClickAsync();
        await page.GetByLabel("Sunday", new() { Exact = true }).SelectOptionAsync("Push B");
        await Expect(page.GetByText("Saved. Sunday is now Push B.")).ToBeAttachedAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Delete Push B" }).ClickAsync();
        await Expect(page.GetByText("It is in your program on Sunday.")).ToBeVisibleAsync();
        await PressAsync(page, "Delete day template");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 3 })).ToHaveTextAsync(["Push day"]);
        await Expect(page.GetByLabel("Sunday", new() { Exact = true })).ToHaveValueAsync("");
        await Expect(page.GetByLabel("Saturday", new() { Exact = true })).Not.ToHaveValueAsync("");
    }

    [Fact]
    public async Task Someone_can_plan_several_weeks_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.WorkoutsUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        foreach (var title in new[] { "Push A", "Push B" })
        {
            await page.GotoAsync($"{apps.WorkoutsUrl}/days/new");
            await page.GetByLabel("Title").FillAsync(title);
            await page.GetByLabel("Movement 1", new() { Exact = true }).FillAsync("Test Press");
            await PressAsync(page, "Save day template");
            await Expect(Movements(page, title)).ToHaveCountAsync(1);
        }

        await Apps.FillWeekAsync(page, "Push A");
        await PressAsync(page, "Add a week");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "My program: week 2" })).ToBeFocusedAsync();
        await Expect(page.GetByLabel("Sunday", new() { Exact = true }).Locator("option:checked")).ToHaveTextAsync("Push A"); // Copied.
        await Apps.FillWeekAsync(page, "Push B");
        await Apps.FitsPhoneAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await Expect(page.GetByText("My program: week 1 of 2")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "View whole week" }).ClickAsync();
        await Expect(page.Locator(".calendar .summary")).ToHaveTextAsync(Enumerable.Repeat("Push A", 7));
        await Apps.FitsPhoneAsync(page);

        await page.GotoAsync($"{apps.WorkoutsUrl}/program");
        await page.GetByRole(AriaRole.Link, new() { Name = "Week 2" }).ClickAsync();
        await PressAsync(page, "Make this the current week");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Week 2 of 2, the current week" })).ToBeFocusedAsync();
        await page.GotoAsync($"{apps.WorkoutsUrl}/week");
        await Expect(page.Locator(".calendar .summary")).ToHaveTextAsync(Enumerable.Repeat("Push B", 7));

        await page.GotoAsync($"{apps.WorkoutsUrl}/program");
        await page.GetByRole(AriaRole.Link, new() { Name = "Week 1" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Delete week 1" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Delete week 1?" })).ToBeFocusedAsync();
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Delete week");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your week" })).ToBeVisibleAsync();
        await Expect(page.GetByLabel("Monday", new() { Exact = true }).Locator("option:checked")).ToHaveTextAsync("Push B");
    }

    [Fact]
    public async Task Someone_can_change_one_day_and_go_back_to_the_program_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        await apps.SignInWithFullWeekAsync(page);
        var change = $"{apps.WorkoutsUrl}/week/{DateTime.Today.AddDays(1):yyyy-MM-dd}";
        var card = Center(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await PressAsync(page, "Next day");
        await card.GetByRole(AriaRole.Link, new() { Name = "Change this day" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(change);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeFocusedAsync();
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Choose Rest");
        await Expect(Dashboard(page)).ToBeFocusedAsync();
        await Expect(card.GetByRole(AriaRole.Heading)).ToHaveTextAsync($"{DateTime.Today.AddDays(1):dddd}");
        await Expect(card.Locator(".summary")).ToHaveTextAsync("Rest");
        await Expect(card.GetByText("Changed for this day")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Change your program" }).ClickAsync();
        foreach (var weekday in Apps.Weekdays)
        {
            await Expect(page.GetByLabel(weekday, new() { Exact = true }).Locator("option:checked")).ToHaveTextAsync("Push A");
        }

        await page.GotoAsync(change);
        await PressAsync(page, "Choose Push A");
        await Expect(card.Locator(".summary")).ToHaveTextAsync("Push A");
        await Expect(card.GetByText("Changed for this day")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Someone_can_keep_several_programs_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        await apps.SignInWithFullWeekAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "All programs" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Create a program" }).ClickAsync();
        await page.GetByLabel("Name", new() { Exact = true }).FillAsync("Cut");
        await page.GetByLabel("Copy another program").SelectOptionAsync("My program");
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Save program");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Cut", Exact = true })).ToBeFocusedAsync();
        await Expect(page.GetByLabel("Sunday", new() { Exact = true }).Locator("option:checked")).ToHaveTextAsync("Push A"); // Copied.
        await page.GetByLabel("Sunday", new() { Exact = true }).SelectOptionAsync("Rest");
        await Expect(page.GetByText("Saved. Sunday is now Rest.")).ToBeAttachedAsync();
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Switch to this program");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your week" })).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await Expect(page.GetByText("Cut", new() { Exact = true })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "View whole week" }).ClickAsync();
        await Expect(page.Locator(".calendar .summary").Last).ToHaveTextAsync("Rest");

        await page.GotoAsync($"{apps.WorkoutsUrl}/programs");
        await Apps.FitsPhoneAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "Delete My program" }).ClickAsync();
        await PressAsync(page, "Delete program");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync(["Cut"]);
    }

    [Fact]
    public async Task Someone_can_log_a_workout_during_it_or_afterwards_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        await apps.SignInWithFullWeekAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = $"Set the numbers for {DateTime.Today.DayOfWeek}" }).ClickAsync();
        await page.GetByLabel("Sets").First.FillAsync("2");
        await page.GetByLabel("Reps from").First.FillAsync("8");
        await page.GetByLabel("Reps to").First.FillAsync("12");
        await page.GetByLabel("Weight (lb)").First.FillAsync("62.5");
        await PressAsync(page, "Save numbers");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "My program" })).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await PressAsync(page, "Start session");
        await Expect(page.GetByText("Set 1 of 2: aim for 8-12 reps at 62.5 lb")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Set 1 done");
        await Expect(page.GetByText("Done: 1 set of 8 at 62.5 lb")).ToBeVisibleAsync();
        await PressAsync(page, "Set 2 done"); // The same again.
        await Expect(page.GetByText("Done: 2 sets of 8 at 62.5 lb")).ToBeVisibleAsync();
        await Expect(page.GetByText("You've done every set you planned.")).ToBeFocusedAsync();
        await Apps.FitsPhoneAsync(page);

        // Closing the page loses nothing.
        await page.GotoAsync(apps.WorkoutsUrl);
        await page.GetByRole(AriaRole.Link, new() { Name = "Continue session: Push A" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Test Dips" })).ToBeVisibleAsync(); // The next one.
        await Expect(page.GetByText("No sets or reps planned")).ToBeVisibleAsync();
        await PressAsync(page, "Test Press: 2 of 2 sets");
        await Expect(page.GetByText("Done: 2 sets of 8 at 62.5 lb")).ToBeVisibleAsync();
        await PressAsync(page, "Add another set");
        await Expect(page.GetByLabel("Reps", new() { Exact = true })).ToBeFocusedAsync();
        await Expect(page.GetByText("Extra set, set 3")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await page.GetByLabel("Reps", new() { Exact = true }).FillAsync("6");
        await PressAsync(page, "Finish workout"); // Also saves the set that was only typed.
        await Expect(Logged(page)).ToHaveTextAsync(["Test Press: 8 reps at 62.5 lb, 8 reps at 62.5 lb, 6 reps at 62.5 lb", "Test Dips: Not done"]);
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Change workout" }).ClickAsync();
        await PressAsync(page, "Change Test Dips");
        await page.Keyboard.TypeAsync("12");
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Save workout");
        await Expect(Logged(page)).ToHaveTextAsync(["Test Press: 8 reps at 62.5 lb, 8 reps at 62.5 lb, 6 reps at 62.5 lb", "Test Dips: 1 set of 12"]);

        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await Expect(Center(page).Locator(".summary")).ToHaveTextAsync("Done: Push A");
        var today = DateTime.Today.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
        await Expect(page.GetByText($"Best set on {today}: 8 reps at 62.5 lb")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "All movements" }).ClickAsync();
        await Expect(page.Locator(".cards > li h2")).ToHaveTextAsync(["Test Press", "Test Dips"]);
        await Apps.FitsPhoneAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "Test Dips" }).ClickAsync();
        await Expect(page.GetByText($"Your best set: 12 reps, on {today}")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await page.ReloadAsync(); // The server knows the address.
        await page.GetByRole(AriaRole.Link, new() { Name = today }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Push A" })).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "LifeSync Workouts" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Log a session" }).ClickAsync();
        var yesterday = DateTime.Today.AddDays(-1); // Only today has numbers in the program.
        await page.GetByLabel("Date", new() { Exact = true }).FillAsync(yesterday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        await page.GetByLabel("Set 1: reps").First.FillAsync("5");
        await PressAsync(page, "Didn't do it: Test Dips");
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Save workout");
        await Expect(page.GetByText(yesterday.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture))).ToBeVisibleAsync();
        await Expect(Logged(page)).ToHaveTextAsync(["Test Press: 1 set of 5", "Test Dips: Not done"]);

        await page.GetByRole(AriaRole.Link, new() { Name = "Delete workout" }).ClickAsync();
        await PressAsync(page, "Delete workout");
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Past workouts" }).ClickAsync();
        await Expect(page.Locator(".cards > li")).ToHaveCountAsync(1);
        await Apps.FitsPhoneAsync(page);
    }

    [Fact]
    public async Task Someone_can_go_through_the_days_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        await apps.SignInWithFullWeekAsync(page);
        await page.GotoAsync(apps.WorkoutsUrl);

        var cards = page.Locator(".carousel > ol > li");
        await IsCenteredAsync(page, page.Locator("[aria-current=date]"));
        await PressAsync(page, "Next day");
        await IsCenteredAsync(page, page.Locator("[aria-current=date] + li"));
        await Expect(Center(page).GetByRole(AriaRole.Link)).ToHaveTextAsync(["Change this day"]);
        await PressAsync(page, "Next day");
        await PressAsync(page, "Next day"); // Before the first one has finished scrolling.
        await IsCenteredAsync(page, page.Locator("[aria-current=date] + li + li + li"));

        // As a swipe does.
        await page.EvaluateAsync("document.querySelector('.carousel > ol').scrollTo({ left: 0, behavior: 'instant' })");
        await IsCenteredAsync(page, cards.First);
        await Apps.FitsPhoneAsync(page);

        // The arrow keys work too.
        await page.Locator(".carousel > ol").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await IsCenteredAsync(page, cards.Nth(1));
        await Center(page).GetByRole(AriaRole.Link, new() { Name = "Log session" }).FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await IsCenteredAsync(page, cards.Nth(2));
        await Expect(page.Locator(".carousel > ol")).ToBeFocusedAsync(); // The link that had focus can't be used now.
    }

    [Fact]
    public async Task Someone_can_do_something_else_than_planned_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.WorkoutsUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await page.GetByRole(AriaRole.Link, new() { Name = "Start a session" }).ClickAsync();
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Begin an empty workout");
        await page.GetByLabel("Movement to add").FillAsync("Test Press");
        await page.Keyboard.PressAsync("Enter");
        await page.GetByLabel("Reps", new() { Exact = true }).FillAsync("8");
        await page.GetByLabel("Weight (lb)").FillAsync("62.5");
        await PressAsync(page, "Swap movement"); // Also saves the set that was only typed.
        await Apps.FitsPhoneAsync(page);
        await page.GetByLabel("Movement instead of Test Press").FillAsync("Test Dips");
        await PressAsync(page, "Swap movement");
        await page.GetByLabel("Reps", new() { Exact = true }).FillAsync("12");
        await Apps.FitsPhoneAsync(page);

        // The next movement can be changed before getting to it.
        await PressAsync(page, "Add a movement");
        await page.GetByLabel("Movement to add").FillAsync("Test Rowing");
        await PressAsync(page, "Add movement");
        await PressAsync(page, "Test Press: 1 set");
        await PressAsync(page, "Next movement");
        await Expect(page.GetByText("Next: Test Rowing")).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Change next movement");
        await page.GetByLabel("Movement instead of Test Rowing").FillAsync("Test Curl");
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Swap movement");
        await Expect(page.GetByText("Next: Test Curl")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Test Dips" })).ToBeFocusedAsync();
        await PressAsync(page, "Finish workout");
        await Expect(Logged(page)).ToHaveTextAsync(["Test Press: 1 set of 8 at 62.5 lb", "Test Dips: 1 set of 12", "Test Curl: Not done"]);

        // The next time, the same numbers are filled in.
        await page.GotoAsync($"{apps.WorkoutsUrl}/workouts/begin");
        await PressAsync(page, "Begin an empty workout");
        await page.GetByLabel("Movement to add").FillAsync("test press");
        await PressAsync(page, "Add movement");
        await Expect(page.GetByText("Last time")).ToContainTextAsync("1 set of 8 at 62.5 lb");
        await PressAsync(page, "Set 1 done");
        await Expect(page.GetByText("Done: 1 set of 8 at 62.5 lb")).ToBeVisibleAsync();
        await PressAsync(page, "Finish workout");
        await Expect(Logged(page)).ToHaveTextAsync(["test press: 1 set of 8 at 62.5 lb"]);

        await page.GotoAsync($"{apps.WorkoutsUrl}/workouts/new");
        await page.GetByLabel("Movement", new() { Exact = true }).FillAsync("Test Rowing");
        await page.GetByLabel("Set 1: reps").FillAsync("10");
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Save workout");
        await Expect(Logged(page)).ToHaveTextAsync(["Test Rowing: 1 set of 10"]);
        await page.GetByRole(AriaRole.Link, new() { Name = "Change workout" }).ClickAsync();
        await PressAsync(page, "Swap Test Rowing");
        await page.GetByLabel("Movement instead of Test Rowing").FillAsync("Test Curl");
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Save workout");
        await Expect(Logged(page)).ToHaveTextAsync(["Test Curl: 1 set of 10"]);
    }

    [Fact]
    public async Task Someone_sets_a_goal_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        await apps.SignInToWorkoutsAsync(page);
        await Apps.FitsPhoneAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "Lose weight" }).ClickAsync();
        await Expect(page.GetByLabel("Goal", new() { Exact = true })).ToHaveValueAsync("LoseWeight");
        await Apps.FillInGoalAsync(page);
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Save goal");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your goal: Lose weight" })).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new("^[12],\\d{3} calories a day$") })).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Change the numbers" }).ClickAsync();
        await page.GetByLabel("Calories a day").FillAsync("2000");
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "Save numbers");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "2,000 calories a day" })).ToBeVisibleAsync();
        await page.GotoAsync(apps.WorkoutsUrl);
        await Expect(page.GetByText("Lose weight: 2,000 calories and")).ToBeVisibleAsync();

        await page.GotoAsync($"{apps.WorkoutsUrl}/goal/delete");
        await PressAsync(page, "Delete goal");
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Set a goal" })).ToBeVisibleAsync(); // And no question.
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "What's your goal?" })).ToBeHiddenAsync();
    }

    [Fact]
    public async Task Someone_logs_their_weight_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        await apps.SignInToWorkoutsAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "Track your weight" }).ClickAsync();
        await Apps.FitsPhoneAsync(page);
        await page.GetByLabel("Date").FillAsync($"{DateTime.Today.AddDays(-7):yyyy-MM-dd}");
        await page.GetByLabel("Weight (lb)").FillAsync("178");
        await page.GetByLabel("I agree").CheckAsync();
        await PressAsync(page, "Save weight");
        await Expect(page.GetByText("Saved for")).ToBeFocusedAsync();
        await Apps.FitsPhoneAsync(page);

        await page.GotoAsync(apps.WorkoutsUrl);
        await page.GetByLabel("Weight today (lb)").FillAsync("176.4");
        await Apps.FitsPhoneAsync(page);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByText("Today: 176.4 lb. This week's average so far is 176.4 lb, 1.6 lb less than last week's 178 lb."))
            .ToBeFocusedAsync();
        await Expect(page.GetByLabel("Weight today (lb)")).ToBeHiddenAsync();
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "All weights" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Stop and delete all weights" }).ClickAsync();
        await PressAsync(page, "Delete weights");
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Track your weight" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_fills_in_missed_sessions_on_a_phone()
    {
        static string Heading(int daysAgo) =>
            $"Missed session: {DateTime.Today.AddDays(-daysAgo).ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture)}";

        var page = await apps.NewPageAsync(phone: true);
        await apps.SignInWithFullWeekAsync(page);
        await page.GotoAsync(apps.WorkoutsUrl);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Fill them in" })).ToBeHiddenAsync(); // Their program is new.

        await page.GotoAsync($"{apps.WorkoutsUrl}/workouts/new?date={DateTime.Today.AddDays(-4):yyyy-MM-dd}");
        await page.GetByLabel("Set 1: reps").First.FillAsync("5");
        await PressAsync(page, "Didn't do it: Test Dips");
        await PressAsync(page, "Save workout");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Change workout" })).ToBeVisibleAsync();

        await page.GotoAsync(apps.WorkoutsUrl);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "3 sessions without a log" })).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "Fill them in" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = Heading(3) })).ToBeFocusedAsync();
        await Apps.FitsPhoneAsync(page);
        await page.GetByLabel("Set 1: reps").First.FillAsync("6");
        await PressAsync(page, "Didn't do it: Test Dips");
        await PressAsync(page, "Save workout");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = Heading(2) })).ToBeFocusedAsync();
        await Expect(page.GetByLabel("Set 1: reps").First).ToHaveValueAsync(""); // Nothing stays from the day before.
        await PressAsync(page, "Skip");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = Heading(1) })).ToBeFocusedAsync();

        // Leaving loses nothing, and the last one leads back to the start page.
        await page.GetByRole(AriaRole.Link, new() { Name = "Finish later" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "1 session without a log" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Fill it in" }).ClickAsync();
        await PressAsync(page, "Skip");
        await Expect(Dashboard(page)).ToBeFocusedAsync();
        await page.ReloadAsync();
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Fill it in" })).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Past workouts" }).ClickAsync();
        await Expect(page.Locator(".cards > li")).ToHaveCountAsync(2);
    }

    [Fact]
    public async Task Someone_gets_suggestions_after_their_program_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        await apps.SignInWithFullWeekAsync(page);
        await apps.LogTwoRoundsAsync(page, "Test Dips");

        await page.GotoAsync(apps.WorkoutsUrl);
        var popup = page.GetByRole(AriaRole.Dialog, new() { Name = "Congrats on a great program!" });
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "12 sessions without a log" })).ToBeVisibleAsync();
        await Expect(popup).ToBeHiddenAsync(); // The missed sessions come first.
        await PressAsync(page, "Skip all");
        await Expect(popup).ToBeVisibleAsync();
        await Expect(popup.GetByRole(AriaRole.Button, new() { Name = "See suggestions" })).ToBeFocusedAsync();
        await Apps.FitsPhoneAsync(page);
        await PressAsync(page, "See suggestions");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "My program" })).ToBeFocusedAsync();
        await Expect(Marks(page)).ToHaveTextAsync(["+Test Press: Ready for more weight or reps", "−Test Dips: Make it easier, or rest more between sets or days"]);
        await Apps.FitsPhoneAsync(page);

        // A change answers the suggestion.
        await page.GetByRole(AriaRole.Link, new() { Name = $"Set the numbers for {DateTime.Today.DayOfWeek}" }).ClickAsync();
        await Expect(Marks(page)).ToHaveCountAsync(2);
        await Apps.FitsPhoneAsync(page);
        await page.GetByLabel("Reps from").First.FillAsync("6");
        await PressAsync(page, "Save numbers");
        await Expect(Marks(page)).ToHaveTextAsync(["−Test Dips: Make it easier, or rest more between sets or days"]);

        // The start page only says it once.
        await page.GotoAsync(apps.WorkoutsUrl);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await Expect(popup).ToBeHiddenAsync();

        await page.GotoAsync($"{apps.WorkoutsUrl}/program");
        await PressAsync(page, "Turn off suggestions");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Turn on suggestions" })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your week" })).ToBeFocusedAsync();
        await Expect(Marks(page)).ToHaveCountAsync(0);
    }

    private static ILocator Marks(IPage page) => page.Locator(".suggestion");

    /// <summary>What the page of a workout says for each movement.</summary>
    private static ILocator Logged(IPage page) => page.Locator("main ol > li");

    private static Task PressAsync(IPage page, string button) =>
        page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();

    /// <summary>What the program page lists for a day template.</summary>
    private static ILocator Movements(IPage page, string title) =>
        page.Locator(".cards > li").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true }) })
            .GetByRole(AriaRole.Listitem);
}
