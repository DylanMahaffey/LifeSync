namespace LoginServer.Tests;

public class SourceAppTests(LoginServerFactory server) : IClassFixture<LoginServerFactory>
{
    private const string FromApp = "/connect/authorize?client_id=web&scope=openid";
    private readonly Browser _browser = server.CreateBrowser();

    /// <summary>Registers, confirms, and returns the emailed link and the address people are sent to next.</summary>
    private async Task<(string Link, string Next)> RegisterAndConfirmAsync(string app)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        await _browser.SubmitAsync($"/account/register?app={Uri.EscapeDataString(app)}",
            new() { ["DisplayName"] = "Ada", ["Email"] = email, ["Password"] = LoginServerFactory.Password },
            "/account/register");
        var link = Mailbox.LinkIn(await server.Mailbox.WaitForAsync(email, "Confirm your email"));
        var response = await _browser.SubmitAsync(
            link, new() { ["Password"] = LoginServerFactory.Password }, "/account/confirm-email");
        return (link, response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Confirming_a_new_account_leads_back_to_the_app() =>
        Assert.Equal(LoginServerFactory.SignInUrl, (await RegisterAndConfirmAsync("web")).Next);

    [Theory]
    [InlineData("unknown")]
    [InlineData("https://evil.test/")]
    [InlineData("mobile")] // Known, but has no address to go back to.
    public async Task Other_apps_lead_to_this_servers_own_sign_in_page(string app)
    {
        var (link, next) = await RegisterAndConfirmAsync(app);
        Assert.Equal("/account/login", next);
        Assert.Equal(app == "mobile", link.Contains("app=", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("https://evil.test/")]
    [InlineData("//evil.test")]
    public async Task A_changed_link_cannot_lead_to_another_site(string app)
    {
        var user = await server.CreateUserAsync();
        await _browser.SubmitAsync("/account/forgot-password?app=web", new() { ["Email"] = user.Email! });
        var link = Mailbox.LinkIn(await server.Mailbox.WaitForAsync(user.Email!, "Reset your password"));
        Assert.EndsWith("&app=web", link, StringComparison.Ordinal);

        var changed = link.Replace("app=web", $"app={Uri.EscapeDataString(app)}", StringComparison.Ordinal);
        (await _browser.SubmitAsync(changed, new() { ["Password"] = "a different long phrase" }))
            .RedirectsTo("/account/login");
    }

    [Fact]
    public async Task Resetting_a_password_leads_back_to_the_app()
    {
        var user = await server.CreateUserAsync();
        await _browser.SubmitAsync("/account/forgot-password?app=web", new() { ["Email"] = user.Email! });
        var link = Mailbox.LinkIn(await server.Mailbox.WaitForAsync(user.Email!, "Reset your password"));
        (await _browser.SubmitAsync(link, new() { ["Password"] = "a different long phrase" }))
            .RedirectsTo(LoginServerFactory.SignInUrl);
    }

    [Fact]
    public async Task The_sign_in_page_passes_the_app_on()
    {
        var page = await _browser.GetAsync($"/account/login?returnUrl={Uri.EscapeDataString(FromApp)}");
        await page.ShowsAsync("/account/register?app=web");
        await page.ShowsAsync("/account/forgot-password?app=web");
    }

    [Fact]
    public async Task A_new_confirmation_link_remembers_the_app()
    {
        var user = await server.CreateUserAsync(confirmed: false);
        await _browser.SignInAsync(user.Email!, page: $"/account/login?returnUrl={Uri.EscapeDataString(FromApp)}");
        var link = Mailbox.LinkIn(await server.Mailbox.WaitForAsync(user.Email!, "Confirm your email"));
        Assert.EndsWith("&app=web", link, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_two_step_page_that_times_out_remembers_the_app()
    {
        var response = await _browser.GetAsync($"/account/login/mfa?returnUrl={Uri.EscapeDataString(FromApp)}");
        response.RedirectsTo("/account/login?ReturnUrl=%2Fconnect%2Fauthorize%3Fclient_id%3Dweb");
    }
}
