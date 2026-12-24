using System.Net;
using LoginServer.Data;
using LoginServer.Email;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoginServer.Tests;

public class AccountTests(LoginServerFactory server) : IClassFixture<LoginServerFactory>
{
    private const string Password = LoginServerFactory.Password;
    private const string NewPassword = "a different long phrase";
    private readonly Browser _browser = server.CreateBrowser();

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private Task<HttpResponseMessage> RegisterAsync(string email, string password = Password) =>
        _browser.SubmitAsync("/account/register",
            new() { ["DisplayName"] = "Ada", ["Email"] = email, ["Password"] = password });

    [Fact]
    public async Task Registering_confirming_and_signing_in_works()
    {
        var email = NewEmail();
        (await RegisterAsync(email)).RedirectsTo("/account/check-email");
        var link = Mailbox.LinkIn(await server.Mailbox.WaitForAsync(email, "Confirm your email"));

        (await _browser.SubmitAsync(link, new() { ["Password"] = Password }, "/account/confirm-email"))
            .RedirectsTo("/account/login");
        (await _browser.SignInAsync(email)).RedirectsTo("/");
        Assert.True(await _browser.IsSignedInAsync());
    }

    [Fact]
    public async Task New_accounts_get_version_7_ids()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        await using var scope = server.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<LoginDbContext>().Users
            .SingleAsync(u => u.Email == email, TestContext.Current.CancellationToken);
        Assert.Equal(7, user.Id.Version);
    }

    [Fact]
    public async Task Confirming_needs_the_password_chosen_at_registration()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var link = Mailbox.LinkIn(await server.Mailbox.WaitForAsync(email, "Confirm your email"));

        await (await _browser.SubmitAsync(link, new() { ["Password"] = "someone else's guess" }, "/account/confirm-email"))
            .ShowsAsync("The password is wrong");
        await _browser.SignInAsync(email);
        Assert.False(await _browser.IsSignedInAsync());
    }

    [Fact]
    public async Task Unconfirmed_users_cannot_sign_in_and_get_a_new_link()
    {
        var user = await server.CreateUserAsync(confirmed: false);
        (await _browser.SignInAsync(user.Email!)).RedirectsTo("/account/check-email");
        await server.Mailbox.WaitForAsync(user.Email!, "Confirm your email");
        Assert.False(await _browser.IsSignedInAsync());
    }

    [Fact]
    public async Task Registering_a_taken_email_looks_the_same_and_tells_the_owner()
    {
        var user = await server.CreateUserAsync();
        (await RegisterAsync(user.Email!)).RedirectsTo("/account/check-email");
        await server.Mailbox.WaitForAsync(user.Email!, "You already have an account");
    }

    [Fact]
    public async Task The_check_email_page_says_when_emails_are_only_printed()
    {
        await using var printing = server.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<IEmailTransport, ConsoleEmailTransport>()));
        using var http = printing.CreateClient(new() { BaseAddress = new Uri("https://login.test") });
        await (await http.GetAsync("/account/check-email")).ShowsAsync("no email was sent");
    }

    [Fact]
    public async Task The_check_email_page_has_no_development_notice_when_emails_are_sent()
    {
        var response = await _browser.GetAsync("/account/check-email");
        await response.ShowsAsync("we've sent a message");
        Assert.DoesNotContain("Development", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("short", "at least 12")]
    [InlineData("aaaaaaaaaaaaaaa", "different characters")]
    public async Task Weak_passwords_are_rejected(string password, string message) =>
        await (await RegisterAsync(NewEmail(), password)).ShowsAsync(message);

    [Fact]
    public async Task Sign_in_failures_do_not_reveal_which_emails_exist()
    {
        const string message = "That email and password don't match";
        var user = await server.CreateUserAsync();
        var unconfirmed = await server.CreateUserAsync(confirmed: false);
        await (await _browser.SignInAsync(user.Email!, "wrong password!")).ShowsAsync(message);
        await (await _browser.SignInAsync(unconfirmed.Email!, "wrong password!")).ShowsAsync(message);
        await (await _browser.SignInAsync(NewEmail(), "wrong password!")).ShowsAsync(message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Repeated_failures_lock_the_account(bool confirmed)
    {
        var user = await server.CreateUserAsync(confirmed: confirmed);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await _browser.SignInAsync(user.Email!, "wrong password!");
        }

        await (await _browser.SignInAsync(user.Email!)).ShowsAsync("too many attempts");
        Assert.False(await _browser.IsSignedInAsync());
    }

    public static TheoryData<string> OtherSites => ["https://evil.test/", "//evil.test/", "/\\evil.test/"];

    [Theory]
    [MemberData(nameof(OtherSites))]
    public async Task Sign_in_never_redirects_to_another_site(string returnUrl)
    {
        var user = await server.CreateUserAsync();
        var response = await _browser.SignInAsync(
            user.Email!, page: $"/account/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Unknown_addresses_show_a_page_with_a_not_found_status()
    {
        var response = await _browser.GetAsync("/no-such-page");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page not found", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Forms_without_an_antiforgery_token_are_rejected()
    {
        var response = await _browser.Http.PostAsync("/account/login",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["Email"] = "a@b.test", ["Password"] = "x" }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Resetting_a_password_replaces_it_and_the_link_works_once()
    {
        var user = await server.CreateUserAsync();
        await _browser.SubmitAsync("/account/forgot-password", new() { ["Email"] = user.Email! });
        var link = Mailbox.LinkIn(await server.Mailbox.WaitForAsync(user.Email!, "Reset your password"));
        var fields = new Dictionary<string, string> { ["Password"] = NewPassword };

        (await _browser.SubmitAsync(link, fields, "/account/reset-password")).RedirectsTo("/account/login");
        await (await _browser.SubmitAsync(link, fields, "/account/reset-password")).ShowsAsync("Invalid token");
        await (await _browser.SignInAsync(user.Email!)).ShowsAsync("don't match");
        (await _browser.SignInAsync(user.Email!, NewPassword)).RedirectsTo("/");
    }

    [Fact]
    public async Task Forgotten_password_for_an_unknown_email_looks_the_same_and_sends_nothing()
    {
        var email = NewEmail();
        (await _browser.SubmitAsync("/account/forgot-password", new() { ["Email"] = email }))
            .RedirectsTo("/account/check-email");
        await Task.Delay(200);
        Assert.Equal(0, server.Mailbox.Count(email));
    }

    [Fact]
    public async Task Changing_a_password_needs_the_current_one()
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        const string page = "/account/change-password";

        await (await _browser.SubmitAsync(page, new() { ["CurrentPassword"] = "wrong password!", ["NewPassword"] = NewPassword }))
            .ShowsAsync("current password is wrong");
        (await _browser.SubmitAsync(page, new() { ["CurrentPassword"] = Password, ["NewPassword"] = NewPassword }))
            .RedirectsTo("/account/profile");
        Assert.True(await _browser.IsSignedInAsync());
        (await server.CreateBrowser().SignInAsync(user.Email!, NewPassword)).RedirectsTo("/");
    }

    [Fact]
    public async Task Profile_changes_are_saved_and_shown_as_text()
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        (await _browser.SubmitAsync("/account/profile", new() { ["DisplayName"] = "<b>Countess</b>", ["GivenName"] = "Ada" }))
            .RedirectsTo("/account/profile");
        var html = await (await _browser.GetAsync("/account/profile")).Content.ReadAsStringAsync();
        Assert.Contains("&lt;b&gt;Countess", html);
        Assert.DoesNotContain("<b>Countess", html);
    }

    private async Task<HttpResponseMessage> ChooseUsernameAsync(string username, string? returnUrl = null)
    {
        await _browser.SignInAsync((await server.CreateUserAsync(hasUsername: false)).Email!);
        return await _browser.SubmitAsync(
            $"/account/username?returnUrl={Uri.EscapeDataString(returnUrl ?? "/")}", new() { ["Username"] = username });
    }

    [Fact]
    public async Task A_username_is_saved_in_lowercase_and_cannot_be_changed()
    {
        var username = LoginServerFactory.NewUsername();
        (await ChooseUsernameAsync(username.ToUpperInvariant())).RedirectsTo("/");
        await (await _browser.GetAsync("/account/profile")).ShowsAsync($"<strong>{username}</strong>");

        (await _browser.GetAsync("/account/username")).RedirectsTo("/");
        (await _browser.SubmitAsync(
            "/account/profile", new() { ["Username"] = "another" }, "/account/username")).RedirectsTo("/");
        await (await _browser.GetAsync("/account/profile")).ShowsAsync($"<strong>{username}</strong>");
    }

    [Fact]
    public async Task Choosing_a_username_counts_as_a_change_to_the_profile()
    {
        var user = await server.CreateUserAsync(hasUsername: false);
        await _browser.SignInAsync(user.Email!);
        await _browser.SubmitAsync("/account/username", new() { ["Username"] = LoginServerFactory.NewUsername() });

        var updatedAtUtc = await server.WithUserAsync(user, (_, saved) => Task.FromResult(saved.UpdatedAtUtc));
        Assert.True(updatedAtUtc > user.UpdatedAtUtc, "Apps wouldn't know that they have to update their copy.");
    }

    [Theory]
    [InlineData("", "required")]
    [InlineData("al", "minimum length of 3")]
    [InlineData("a234567890123456789012345678901", "maximum length of 30")]
    [InlineData("ada lovelace", "only letters and numbers")]
    [InlineData("ada/../admin", "only letters and numbers")]
    [InlineData("-ada", "only letters and numbers")]
    [InlineData("ada--l", "only letters and numbers")]
    [InlineData("ad\u00e4", "only letters and numbers")]
    [InlineData("New", "isn't available")]
    public async Task Unusable_usernames_are_refused(string username, string message)
    {
        await (await ChooseUsernameAsync(username)).ShowsAsync(message);
        await (await _browser.GetAsync("/account/profile")).ShowsAsync("Choose a username");
    }

    [Fact]
    public async Task Two_people_cannot_have_the_same_username()
    {
        var username = (await server.CreateUserAsync()).Handle!;
        await (await ChooseUsernameAsync(username.ToUpperInvariant())).ShowsAsync("isn't available");
    }

    [Theory]
    [MemberData(nameof(OtherSites))]
    public async Task Choosing_a_username_never_redirects_to_another_site(string returnUrl)
    {
        var response = await ChooseUsernameAsync(LoginServerFactory.NewUsername(), returnUrl);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Choosing_a_username_needs_a_session() =>
        (await _browser.GetAsync("/account/username")).RedirectsTo("https://login.test/account/login");

    [Fact]
    public async Task Signing_out_ends_the_session()
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        await _browser.SubmitAsync("/account/logout", []);
        Assert.False(await _browser.IsSignedInAsync());
    }

    [Fact]
    public async Task Mfa_can_be_turned_on_and_is_then_required()
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        await _browser.GetAsync("/account/mfa");
        var key = await server.WithUserAsync(user, (users, current) => users.GetAuthenticatorKeyAsync(current));

        await (await _browser.SubmitAsync("/account/mfa",
            new() { ["Code"] = Totp.Code(key!), ["Password"] = "wrong password!" }, "/account/mfa?handler=Enable"))
            .ShowsAsync("The password is wrong");
        await (await _browser.SubmitAsync("/account/mfa",
            new() { ["Code"] = Totp.Code(key!), ["Password"] = Password }, "/account/mfa?handler=Enable"))
            .ShowsAsync("Save these recovery codes");
        Assert.True(await _browser.IsSignedInAsync());

        var other = server.CreateBrowser();
        (await other.SignInAsync(user.Email!)).RedirectsTo("/account/login/mfa");
        Assert.False(await other.IsSignedInAsync());
        await (await other.SubmitAsync("/account/login/mfa", new() { ["Code"] = "abcde" })).ShowsAsync("didn't work");
        (await other.SubmitAsync("/account/login/mfa", new() { ["Code"] = Totp.Code(key!) })).RedirectsTo("/");
        Assert.True(await other.IsSignedInAsync());
    }

    [Fact]
    public async Task Recovery_codes_work_once()
    {
        var user = await server.CreateUserAsync();
        var (_, code) = await server.EnableMfaAsync(user);
        await _browser.SignInAsync(user.Email!);
        (await _browser.SubmitAsync("/account/login/mfa", new() { ["Code"] = code })).RedirectsTo("/");

        var other = server.CreateBrowser();
        await other.SignInAsync(user.Email!);
        await (await other.SubmitAsync("/account/login/mfa", new() { ["Code"] = code })).ShowsAsync("didn't work");
    }

    [Theory]
    [MemberData(nameof(OtherSites))]
    public async Task Signing_in_with_a_code_never_redirects_to_another_site(string returnUrl)
    {
        var user = await server.CreateUserAsync();
        var (_, code) = await server.EnableMfaAsync(user);
        await _browser.SignInAsync(user.Email!);
        var response = await _browser.SubmitAsync(
            $"/account/login/mfa?returnUrl={Uri.EscapeDataString(returnUrl)}", new() { ["Code"] = code });
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Mfa_secrets_are_encrypted_in_the_database()
    {
        var user = await server.CreateUserAsync();
        var (key, code) = await server.EnableMfaAsync(user);
        await using var scope = server.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<LoginDbContext>().UserTokens
            .Where(token => token.UserId == user.Id).Select(token => token.Value).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, stored.Count);
        Assert.All(stored, value =>
        {
            Assert.DoesNotContain(key, value);
            Assert.DoesNotContain(code, value);
        });
    }

    [Fact]
    public async Task Pages_send_security_headers_and_secure_cookies()
    {
        var user = await server.CreateUserAsync();
        var response = await _browser.SignInAsync(user.Email!);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-login=", StringComparison.Ordinal));
        Assert.Contains("secure", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);

        var page = await _browser.GetAsync("/account/login");
        Assert.Contains("frame-ancestors 'none'", page.Headers.GetValues("Content-Security-Policy").Single());
        Assert.True(page.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Too_many_posts_are_refused()
    {
        await using var limited = new LoginServerFactory { AccountPostsPerMinute = 2 };
        var browser = limited.CreateBrowser();
        await browser.SignInAsync(NewEmail());
        await browser.SignInAsync(NewEmail());
        Assert.Equal(HttpStatusCode.TooManyRequests, (await browser.SignInAsync(NewEmail())).StatusCode);
    }

    [Fact]
    public async Task Health_check_passes() =>
        Assert.Equal(HttpStatusCode.OK, (await _browser.GetAsync("/health")).StatusCode);
}
