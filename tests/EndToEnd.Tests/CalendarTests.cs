using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

public class CalendarTests(Apps apps)
{
    private static ILocator SignInLink(IPage page) => page.GetByRole(AriaRole.Link, new() { Name = "Sign in" });
    private static ILocator Week(IPage page) => page.GetByRole(AriaRole.Heading, new() { Name = "Your week" });

    [Fact]
    public async Task Someone_can_sign_in_to_see_their_week_and_sign_out_on_a_phone()
    {
        var page = await apps.NewPageAsync(phone: true);
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync(apps.CalendarUrl);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "LifeSync Calendar" })).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);

        await SignInLink(page).ClickAsync();
        await Apps.SignInAsync(page, email);
        await Expect(Week(page)).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync($"{apps.CalendarUrl}/");
        await Expect(page.Locator(".calendar > li")).ToHaveCountAsync(7);
        await Expect(page.Locator(".calendar > [aria-current=date] h2")).ToHaveTextAsync($"Today, {DateTime.Today.DayOfWeek}");
        await Apps.FitsPhoneAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(SignInLink(page)).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync($"{apps.CalendarUrl}/");
    }

    [Fact]
    public async Task Someone_signed_in_to_the_workout_app_enters_without_a_password()
    {
        var page = await apps.NewPageAsync();
        await apps.SignInToWorkoutsAsync(page);
        await page.GotoAsync(apps.CalendarUrl);
        await SignInLink(page).ClickAsync();
        await Expect(Week(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task The_week_shows_the_workouts_and_links_to_them()
    {
        var page = await apps.NewPageAsync();
        await apps.SignInWithFullWeekAsync(page);
        await page.GotoAsync($"{apps.CalendarUrl}/sign-in");
        await Expect(page.GetByText("Planned: Push A")).Not.ToHaveCountAsync(0);

        var today = page.Locator(".calendar > [aria-current=date]");
        await Expect(today).ToContainTextAsync("Planned: Push A");
        await page.IsAccessibleAsync();
        await today.GetByRole(AriaRole.Link, new() { Name = "Push A" }).ClickAsync();
        await Expect(page).ToHaveURLAsync($"{apps.WorkoutsUrl}/week");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "This week" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_can_look_at_the_weeks_before_and_after_this_one()
    {
        var page = await apps.NewPageAsync(phone: true);
        await apps.SignInWithFullWeekAsync(page);
        await page.GotoAsync($"{apps.CalendarUrl}/sign-in");
        var days = page.Locator(".calendar > li");
        async Task MoveAsync(string link) => await page.GetByRole(AriaRole.Link, new() { Name = link }).ClickAsync();

        await MoveAsync("Next week");
        await Expect(days.GetByText("Planned: Push A")).ToHaveCountAsync(7);
        await Expect(page.Locator("h1")).ToContainTextAsync("Week of");
        await page.IsAccessibleAsync();
        await Apps.FitsPhoneAsync(page);
        await page.ReloadAsync();
        await Expect(days.GetByText("Planned: Push A")).ToHaveCountAsync(7);

        await MoveAsync("This week");
        await Expect(Week(page)).ToBeVisibleAsync();
        await MoveAsync("Previous week");
        await Expect(days.GetByText("Nothing logged")).ToHaveCountAsync(7);
        await page.GoBackAsync();
        await Expect(Week(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_who_never_used_the_workout_app_is_told_where_to_plan()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.CalendarUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await page.GetByRole(AriaRole.Link, new() { Name = "workout app" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "LifeSync Workouts" })).ToBeVisibleAsync();
    }
}
