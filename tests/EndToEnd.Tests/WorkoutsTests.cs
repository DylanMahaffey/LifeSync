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
}
