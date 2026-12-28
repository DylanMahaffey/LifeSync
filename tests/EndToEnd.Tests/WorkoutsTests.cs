using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

public class WorkoutsTests(Apps apps)
{
    private static ILocator SignInLink(IPage page) => page.GetByRole(AriaRole.Link, new() { Name = "Sign in" });
    private static ILocator Dashboard(IPage page) => page.GetByRole(AriaRole.Heading, new() { Name = "Your workouts" });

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

        await page.GetByRole(AriaRole.Link, new() { Name = "Create a program" }).ClickAsync();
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
        await Expect(page.Locator(".week > li > p")).ToHaveTextAsync(Enumerable.Repeat("Push day", 7));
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
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your program" })).ToBeVisibleAsync();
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

    private static Task PressAsync(IPage page, string button) =>
        page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();

    /// <summary>What the program page lists for a day template.</summary>
    private static ILocator Movements(IPage page, string title) =>
        page.Locator(".cards > li").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true }) })
            .GetByRole(AriaRole.Listitem);
}
