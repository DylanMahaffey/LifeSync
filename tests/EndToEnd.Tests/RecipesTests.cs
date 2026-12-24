using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EndToEnd.Tests;

public class RecipesTests(Apps apps)
{
    private static ILocator Link(IPage page, string name) => page.GetByRole(AriaRole.Link, new() { Name = name });
    private static ILocator Dashboard(IPage page) => page.GetByRole(AriaRole.Heading, new() { Name = "Your recipes" });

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
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await Apps.FitsPhoneAsync(page);
    }

    [Fact]
    public async Task A_very_long_name_fits_a_phone_screen()
    {
        var page = await apps.NewPageAsync(phone: true);
        await page.RouteAsync("**/api/me", route => route.FulfillAsync(new() { Json = new { name = new string('W', 100) } }));
        await page.GotoAsync(apps.RecipesUrl);
        await Expect(page.GetByText("WWW")).ToBeVisibleAsync();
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
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Expect(Dashboard(page)).ToBeVisibleAsync();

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
        await Expect(Dashboard(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_who_creates_an_account_comes_back_to_the_app()
    {
        var page = await apps.NewPageAsync();
        await page.GotoAsync(apps.RecipesUrl);
        await Link(page, "Create an account").ClickAsync();
        var email = await apps.FillInRegistrationAsync(page);
        await Apps.SignInAsync(page, email);
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");
        await Expect(Dashboard(page)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Someone_who_resets_their_password_comes_back_to_the_app()
    {
        const string newPassword = "a different long phrase";
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync(apps.RecipesUrl);
        await Link(page, "Sign in").ClickAsync();
        await Link(page, "Forgot your password?").ClickAsync();
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByRole(AriaRole.Button, new() { Name = "Email me a link" }).ClickAsync();
        await page.GotoAsync(await apps.Mailbox.WaitForLinkAsync(email, "Reset your password"));
        await page.GetByLabel("New password").FillAsync(newPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Change password" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Your password is changed");
        await Apps.SignInAsync(page, email, newPassword);
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");
        await Expect(Dashboard(page)).ToBeVisibleAsync();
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
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        Assert.Equal("", await page.EvaluateAsync<string>("document.cookie"));
        Assert.Equal(0, await page.EvaluateAsync<int>("localStorage.length + sessionStorage.length"));

        var me = await page.APIRequest.GetAsync($"{apps.RecipesUrl}/api/me");
        Assert.Equal("no-store", me.Headers["cache-control"]);
        Assert.Equal("{\"name\":\"Ada Lovelace\"}", await me.TextAsync());
    }

    [Fact]
    public async Task Very_large_requests_are_refused()
    {
        var page = await apps.NewPageAsync();
        var email = await apps.RegisterAsync(page);
        await page.GotoAsync($"{apps.RecipesUrl}/sign-in");
        await Apps.SignInAsync(page, email);
        await Expect(Dashboard(page)).ToBeVisibleAsync();

        var response = await page.APIRequest.PostAsync($"{apps.RecipesUrl}/api/recipes",
            new() { DataObject = new { title = new string('a', 2 * 1024 * 1024) } });
        Assert.Equal(413, response.Status);
    }

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/recipes/no-such-page")]
    public async Task Unknown_addresses_show_a_page_with_a_not_found_status(string path)
    {
        var page = await apps.NewPageAsync();
        var response = await page.GotoAsync(apps.RecipesUrl + path);
        Assert.Equal(404, response!.Status);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Page not found" })).ToBeVisibleAsync();

        await Link(page, "go to the start page").ClickAsync();
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "LifeSync Recipes" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Unknown_server_addresses_do_not_answer_with_a_page()
    {
        var page = await apps.NewPageAsync();
        var response = await page.APIRequest.GetAsync($"{apps.RecipesUrl}/api/no-such-thing");
        Assert.Equal(404, response.Status);
        Assert.Equal("", await response.TextAsync());
    }

    [Fact]
    public async Task The_keyboard_can_skip_to_the_content()
    {
        var page = await apps.NewPageAsync();
        await page.RouteAsync("**/api/me", route => route.FulfillAsync(new() { Json = new { name = "Ada Lovelace" } }));
        await page.GotoAsync(apps.RecipesUrl);
        await Expect(Dashboard(page)).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(Link(page, "Skip to content")).ToBeInViewportAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync($"{apps.RecipesUrl}/#content");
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
