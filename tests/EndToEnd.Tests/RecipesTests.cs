using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

public class RecipesTests(Apps apps)
{
    private static ILocator Link(IPage page, string name) => page.GetByRole(AriaRole.Link, new() { Name = name });
    private static ILocator Hello(IPage page) => page.GetByRole(AriaRole.Heading, new() { Name = "Hello, Ada Lovelace" });

    [Fact]
    public async Task The_landing_page_opens_without_signing_in()
    {
        var page = await apps.NewPageAsync();
        var errors = new List<string>();
        page.Console += (_, message) =>
        {
            if (message.Type == "error") errors.Add(message.Text);
        };
        page.PageError += (_, error) => errors.Add(error);

        await page.GotoAsync(apps.RecipesUrl);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "LifeSync Recipes" })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_pages_fit_a_phone_screen()
    {
        var page = await apps.NewPageAsync(phone: true);
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync(apps.RecipesUrl);
        await Expect(page.GetByRole(AriaRole.Heading)).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);

        await Link(page, "Sign in").ClickAsync();
        await Apps.SignInAsync(page, email);
        await Expect(Hello(page)).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
    }

    [Fact]
    public async Task A_very_long_name_fits_a_phone_screen()
    {
        var page = await apps.NewPageAsync(phone: true);
        await page.RouteAsync("**/api/me", route => route.FulfillAsync(new() { Json = new { name = new string('W', 100) } }));
        await page.GotoAsync(apps.RecipesUrl);
        await Expect(page.GetByRole(AriaRole.Heading)).ToContainTextAsync("WWW");
        await Apps.FitsPhoneAsync(page);
    }

    [Fact]
    public async Task Someone_can_sign_in_and_out()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync(apps.RecipesUrl);
        await Link(page, "Sign in").ClickAsync();
        await Apps.SignInAsync(page, email);
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");
        await Expect(Hello(page)).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Expect(Hello(page)).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(Link(page, "Sign in")).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");

        // Signing out also ended the central session, so signing in asks for the password again.
        await Link(page, "Sign in").ClickAsync();
        await Expect(page.GetByLabel("Password")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_signed_in_to_another_app_enters_without_a_password()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.SampleUrl}/me");
        await Apps.SignInAsync(page, email);
        await Expect(page).ToHaveURLAsync($"{apps.SampleUrl}/me");

        await page.GotoAsync(apps.RecipesUrl);
        await Link(page, "Sign in").ClickAsync();
        await Expect(Hello(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Create_an_account_opens_the_sign_up_page()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.RecipesUrl);
        await Link(page, "Create an account").ClickAsync();
        await Expect(page).ToHaveURLAsync($"{apps.LoginUrl}/account/register");
    }

    [Fact]
    public async Task A_sign_in_that_fails_leads_back_to_the_landing_page()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync($"{apps.RecipesUrl}/signin-oidc?code=made-up&state=made-up");
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");
        await Expect(Link(page, "Sign in")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Signing_in_leaves_nothing_that_scripts_can_read()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.RecipesUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await Expect(Hello(page)).ToBeVisibleAsync();
        Assert.Equal("", await page.EvaluateAsync<string>("document.cookie"));
        Assert.Equal(0, await page.EvaluateAsync<int>("localStorage.length + sessionStorage.length"));

        var me = await page.APIRequest.GetAsync($"{apps.RecipesUrl}/api/me");
        Assert.Equal("no-store", me.Headers["cache-control"]);
        Assert.Equal("{\"name\":\"Ada Lovelace\"}", await me.TextAsync());
    }

    [Fact]
    public async Task Pages_only_run_their_own_scripts_and_cannot_be_framed()
    {
        var page = await apps.NewPageAsync();
        var response = await page.GotoAsync(apps.RecipesUrl);
        var policy = await response!.HeaderValueAsync("content-security-policy");
        Assert.Contains("script-src 'self';", policy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", policy, StringComparison.Ordinal);
    }
}
