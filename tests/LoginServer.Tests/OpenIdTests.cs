using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LoginServer.OpenId;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace LoginServer.Tests;

public class OpenIdTests(LoginServerFactory server) : IClassFixture<LoginServerFactory>
{
    private const string Verifier = "a-code-verifier-that-is-long-enough-to-be-accepted";
    private const string BasicScopes = "openid email profile offline_access";
    private const string AllScopes =
        $"{BasicScopes} {LoginServerFactory.WorkoutsService} {LoginServerFactory.RecipesService}";
    private readonly Browser _browser = server.CreateBrowser();

    private static string AuthorizeUrl(Dictionary<string, string?>? changes = null)
    {
        var parameters = new Dictionary<string, string?>
        {
            ["client_id"] = "web",
            ["redirect_uri"] = LoginServerFactory.RedirectUri,
            ["response_type"] = "code",
            ["scope"] = BasicScopes,
            ["state"] = "some-state",
            ["nonce"] = "some-nonce",
            ["code_challenge"] = WebEncoders.Base64UrlEncode(
                System.Security.Cryptography.SHA256.HashData(Encoding.ASCII.GetBytes(Verifier))),
            ["code_challenge_method"] = "S256",
        };
        foreach (var (name, value) in changes ?? [])
        {
            parameters[name] = value;
        }

        return QueryHelpers.AddQueryString("/connect/authorize", parameters.Where(p => p.Value is not null));
    }

    private static Dictionary<string, string> CallbackParameters(HttpResponseMessage response)
    {
        response.RedirectsTo(LoginServerFactory.RedirectUri);
        return QueryHelpers.ParseQuery(response.Headers.Location!.Query).ToDictionary(p => p.Key, p => p.Value.ToString());
    }

    private async Task<string> GetCodeAsync(Dictionary<string, string?>? changes = null) =>
        CallbackParameters(await _browser.GetAsync(AuthorizeUrl(changes)))["code"];

    private Task<HttpResponseMessage> TokenAsync(Dictionary<string, string> changes)
    {
        var form = new Dictionary<string, string>
        {
            ["client_id"] = "web",
            ["client_secret"] = LoginServerFactory.ClientSecret,
        };
        foreach (var (name, value) in changes)
        {
            form[name] = value;
        }

        return _browser.Http.PostAsync("/connect/token", new FormUrlEncodedContent(form));
    }

    private Task<HttpResponseMessage> RedeemAsync(string code, string verifier = Verifier, string? secret = null,
        Dictionary<string, string>? changes = null) =>
        TokenAsync(new(changes ?? [])
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["code_verifier"] = verifier,
            ["redirect_uri"] = LoginServerFactory.RedirectUri,
            ["client_secret"] = secret ?? LoginServerFactory.ClientSecret,
        });

    private Task<HttpResponseMessage> RefreshAsync(string token, Dictionary<string, string>? changes = null) =>
        TokenAsync(new(changes ?? []) { ["grant_type"] = "refresh_token", ["refresh_token"] = token });

    private async Task<JsonElement> RefreshForAsync(string service, JsonElement tokens) =>
        await JsonAsync(await RefreshAsync(Text(tokens, "refresh_token"), new() { ["scope"] = service }));

    private async Task<JsonElement> UserInfoAsync(JsonElement tokens)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/connect/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Text(tokens, "access_token"));
        return await JsonAsync(await _browser.Http.SendAsync(request, TestContext.Current.CancellationToken));
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task FailsWithAsync(HttpResponseMessage response, string error)
    {
        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal(error, (await JsonAsync(response)).GetProperty("error").GetString());
    }

    private static JsonElement Claims(string jwt) =>
        JsonDocument.Parse(WebEncoders.Base64UrlDecode(jwt.Split('.')[1])).RootElement;

    private async Task<(Data.ApplicationUser User, JsonElement Tokens)> SignInAndGetTokensAsync(string scope = BasicScopes)
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        var response = await RedeemAsync(await GetCodeAsync(new() { ["scope"] = scope }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (user, await JsonAsync(response));
    }

    private static string Text(JsonElement json, string name) => json.GetProperty(name).GetString()!;

    private static void IsFor(string recipient, JsonElement tokens) =>
        Assert.Equal(recipient, Text(Claims(Text(tokens, "access_token")), "aud"));

    [Fact]
    public async Task Discovery_offers_only_the_secure_flow()
    {
        var document = await JsonAsync(await _browser.GetAsync("/.well-known/openid-configuration"));
        Assert.Equal("https://login.test/", Text(document, "issuer"));
        string[] List(string name) => [.. document.GetProperty(name).EnumerateArray().Select(v => v.GetString()!)];
        Assert.Equal(["S256"], List("code_challenge_methods_supported"));
        Assert.Equal(["code"], List("response_types_supported"));
        Assert.Equal(["authorization_code", "refresh_token"], List("grant_types_supported").Order());
    }

    [Fact]
    public async Task Someone_without_a_username_chooses_one_before_entering_an_app()
    {
        var user = await server.CreateUserAsync(hasUsername: false);
        await _browser.SignInAsync(user.Email!);
        Assert.Equal("interaction_required",
            CallbackParameters(await _browser.GetAsync(AuthorizeUrl(new() { ["prompt"] = "none" })))["error"]);

        var page = await _browser.GetAsync(AuthorizeUrl());
        page.RedirectsTo("/account/username?");
        var username = LoginServerFactory.NewUsername();
        var chosen = await _browser.SubmitAsync(page.Headers.Location!.OriginalString, new() { ["Username"] = username });
        var callback = CallbackParameters(await _browser.GetAsync(chosen.Headers.Location!.OriginalString));
        Assert.Equal("some-state", callback["state"]);

        var tokens = await JsonAsync(await RedeemAsync(callback["code"]));
        Assert.Equal(username, Text(Claims(Text(tokens, "id_token")), "preferred_username"));
    }

    [Fact]
    public async Task Signing_in_through_an_app_returns_to_it_with_tokens()
    {
        var user = await server.CreateUserAsync();
        var challenge = await _browser.GetAsync(AuthorizeUrl());
        challenge.RedirectsTo("https://login.test/account/login");
        var signedIn = await _browser.SignInAsync(user.Email!, page: challenge.Headers.Location!.PathAndQuery);
        signedIn.RedirectsTo("/connect/authorize");
        var callback = CallbackParameters(await _browser.GetAsync(signedIn.Headers.Location!.OriginalString));
        Assert.Equal("some-state", callback["state"]);

        var tokens = await JsonAsync(await RedeemAsync(callback["code"]));
        var id = Claims(Text(tokens, "id_token"));
        Assert.Equal(user.Id.ToString(), Text(id, "sub"));
        Assert.Equal("some-nonce", Text(id, "nonce"));
        Assert.Equal("web", Text(id, "aud"));
        Assert.Equal("Ada Lovelace", Text(id, "name"));
        Assert.Equal(user.Handle, Text(id, "preferred_username"));
        Assert.InRange(id.GetProperty("auth_time").GetInt64(), DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeSeconds(),
            DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        var access = Claims(Text(tokens, "access_token"));
        Assert.Equal(user.Id.ToString(), Text(access, "sub"));
        Assert.False(access.TryGetProperty("email", out _));

        var info = await UserInfoAsync(tokens);
        Assert.Equal(user.Email, Text(info, "email"));
        Assert.True(info.GetProperty("email_verified").GetBoolean());
    }

    [Theory]
    [InlineData("redirect_uri", "https://evil.test/callback")]
    [InlineData("client_id", "unknown")]
    public async Task Untrusted_requests_are_never_redirected(string name, string value)
    {
        var response = await _browser.GetAsync(AuthorizeUrl(new() { [name] = value }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("code_challenge", null)]
    [InlineData("code_challenge_method", "plain")]
    [InlineData("response_type", "token")]
    public async Task Insecure_requests_are_refused(string name, string? value)
    {
        var changes = new Dictionary<string, string?> { [name] = value };
        if (value is null)
        {
            changes["code_challenge_method"] = null;
        }

        var response = await _browser.GetAsync(AuthorizeUrl(changes));
        var location = response.Headers.Location?.OriginalString ?? "";
        Assert.DoesNotContain("/account/login", location);
        Assert.DoesNotContain("code=", location);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest || location.Contains("error="));
    }

    [Fact]
    public async Task Codes_need_the_right_verifier_and_secret_and_work_once()
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        await FailsWithAsync(await RedeemAsync(await GetCodeAsync(), verifier: new string('x', 50)), "invalid_grant");
        await FailsWithAsync(await RedeemAsync(await GetCodeAsync(), secret: "wrong"), "invalid_client");

        var code = await GetCodeAsync();
        Assert.Equal(HttpStatusCode.OK, (await RedeemAsync(code)).StatusCode);
        await FailsWithAsync(await RedeemAsync(code), "invalid_grant");
    }

    [Fact]
    public async Task Mobile_apps_can_sign_in_without_a_secret()
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        const string redirect = "com.example.app:/callback";
        var response = await _browser.GetAsync(AuthorizeUrl(new() { ["client_id"] = "mobile", ["redirect_uri"] = redirect }));
        response.RedirectsTo(redirect);
        var code = QueryHelpers.ParseQuery(response.Headers.Location!.Query)["code"].ToString();
        var tokens = await _browser.Http.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = "mobile",
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["code_verifier"] = Verifier,
            ["redirect_uri"] = redirect,
        }), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, tokens.StatusCode);
    }

    [Fact]
    public async Task Refreshing_keeps_the_original_sign_in_time()
    {
        var (_, tokens) = await SignInAndGetTokensAsync();
        var refreshed = await JsonAsync(await RefreshAsync(Text(tokens, "refresh_token")));
        Assert.NotEqual(Text(tokens, "refresh_token"), Text(refreshed, "refresh_token"));
        Assert.Equal(Claims(Text(tokens, "id_token")).GetProperty("auth_time").GetInt64(),
            Claims(Text(refreshed, "id_token")).GetProperty("auth_time").GetInt64());
    }

    [Fact]
    public async Task Each_access_token_is_for_one_recipient()
    {
        // Signing in gives a token for the login server, also when the app may call services.
        var (user, signedIn) = await SignInAndGetTokensAsync(AllScopes);
        IsFor(LoginServerFactory.LoginUrl, signedIn);

        var workouts = await RefreshForAsync(LoginServerFactory.WorkoutsService, signedIn);
        IsFor(LoginServerFactory.WorkoutsService, workouts);
        Assert.Equal(LoginServerFactory.WorkoutsService, Text(Claims(Text(workouts, "access_token")), "scope"));

        // A service that gets this token can't use it to read the person's name or email address.
        var info = await UserInfoAsync(workouts);
        Assert.Equal(user.Id.ToString(), Text(info, "sub"));
        Assert.Single(info.EnumerateObject());

        var recipes = await RefreshForAsync(LoginServerFactory.RecipesService, workouts);
        IsFor(LoginServerFactory.RecipesService, recipes);

        IsFor(LoginServerFactory.LoginUrl, await JsonAsync(await RefreshAsync(Text(recipes, "refresh_token"))));
    }

    [Theory]
    [InlineData(AllScopes, $"{LoginServerFactory.WorkoutsService} {LoginServerFactory.RecipesService}", "invalid_scope")]
    [InlineData(AllScopes, $"{LoginServerFactory.WorkoutsService} email", "invalid_scope")]
    [InlineData(BasicScopes, LoginServerFactory.WorkoutsService, "invalid_grant")] // Not asked for when signing in.
    public async Task A_service_is_asked_for_when_signing_in_and_then_alone(string signedInWith, string scope, string error)
    {
        var (_, tokens) = await SignInAndGetTokensAsync(signedInWith);
        await FailsWithAsync(await RefreshAsync(Text(tokens, "refresh_token"), new() { ["scope"] = scope }), error);
    }

    [Fact]
    public async Task An_app_that_loses_a_service_gets_no_more_tokens_for_it()
    {
        await using var ownServer = new LoginServerFactory(); // The other tests need the app as it is.
        var tests = new OpenIdTests(ownServer);
        var (_, tokens) = await tests.SignInAndGetTokensAsync(AllScopes);

        await using var scope = ownServer.Services.CreateAsyncScope();
        var apps = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var app = (await apps.FindByClientIdAsync("web", TestContext.Current.CancellationToken))!;
        var descriptor = new OpenIddictApplicationDescriptor();
        await apps.PopulateAsync(descriptor, app, TestContext.Current.CancellationToken);
        Assert.True(descriptor.Permissions.Remove(
            OpenIddictConstants.Permissions.Prefixes.Scope + LoginServerFactory.WorkoutsService));
        await apps.UpdateAsync(app, descriptor, TestContext.Current.CancellationToken);

        Assert.False((await tests.RefreshForAsync(LoginServerFactory.WorkoutsService, tokens))
            .TryGetProperty("access_token", out _));
        IsFor(LoginServerFactory.RecipesService, await tests.RefreshForAsync(LoginServerFactory.RecipesService, tokens));
    }

    [Fact]
    public async Task Refreshing_cannot_name_a_service_as_a_resource()
    {
        var (_, tokens) = await SignInAndGetTokensAsync(AllScopes);
        await FailsWithAsync(await RefreshAsync(Text(tokens, "refresh_token"),
            new() { ["resource"] = LoginServerFactory.WorkoutsService }), "invalid_request");
    }

    [Theory]
    [InlineData("scope")]
    [InlineData("resource")]
    public async Task Redeeming_a_code_never_gives_a_service_token(string parameter)
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        await FailsWithAsync(await RedeemAsync(await GetCodeAsync(new() { ["scope"] = AllScopes }),
            changes: new() { [parameter] = LoginServerFactory.WorkoutsService }), "invalid_request");
    }

    [Theory]
    [InlineData("mobile", "com.example.app:/callback", LoginServerFactory.WorkoutsService)] // May not call any service.
    [InlineData("web", LoginServerFactory.RedirectUri, "other-api")] // Doesn't exist.
    public async Task Apps_only_reach_the_services_in_their_settings(string app, string redirect, string service)
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        var response = await _browser.GetAsync(AuthorizeUrl(new()
        {
            ["client_id"] = app,
            ["redirect_uri"] = redirect,
            ["scope"] = $"openid {service}",
        }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_stops_apps_refreshing()
    {
        var (_, tokens) = await SignInAndGetTokensAsync();
        (await _browser.SubmitAsync("/account/change-password", new()
        {
            ["CurrentPassword"] = LoginServerFactory.Password,
            ["NewPassword"] = "a different long phrase",
        })).RedirectsTo("/account/profile");
        await FailsWithAsync(await RefreshAsync(Text(tokens, "refresh_token")), "invalid_grant");
    }

    /// <summary>
    /// When two refreshes arrive at the same moment, the login server can refuse one. Right after that, it accepts the used
    /// token for a short time, so trying again works. ServiceTokens.cs in src/Calendar relies on this.
    /// </summary>
    [Fact]
    public async Task Apps_that_refresh_twice_at_once_can_try_again_and_go_on()
    {
        var (_, tokens) = await SignInAndGetTokensAsync(AllScopes);
        Dictionary<string, string> scope = new() { ["scope"] = LoginServerFactory.WorkoutsService };
        var answers = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            var first = await RefreshAsync(Text(tokens, "refresh_token"), scope);
            if (first.IsSuccessStatusCode)
            {
                return await JsonAsync(first);
            }

            await FailsWithAsync(first, "invalid_grant");
            return await RefreshForAsync(LoginServerFactory.WorkoutsService, tokens);
        }));
        foreach (var answer in answers)
        {
            IsFor(LoginServerFactory.WorkoutsService, await RefreshForAsync(LoginServerFactory.WorkoutsService, answer));
        }
    }

    [Fact]
    public async Task Apps_can_revoke_a_refresh_token()
    {
        var (_, tokens) = await SignInAndGetTokensAsync();
        var response = await _browser.Http.PostAsync("/connect/revoke", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = "web",
            ["client_secret"] = LoginServerFactory.ClientSecret,
            ["token"] = Text(tokens, "refresh_token"),
        }), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await FailsWithAsync(await RefreshAsync(Text(tokens, "refresh_token")), "invalid_grant");
    }

    [Fact]
    public async Task Silent_sign_in_fails_cleanly_when_signed_out()
    {
        var callback = CallbackParameters(await _browser.GetAsync(AuthorizeUrl(new() { ["prompt"] = "none" })));
        Assert.Equal("login_required", callback["error"]);
    }

    [Theory]
    [InlineData("prompt", "login")]
    [InlineData("max_age", "0")]
    public async Task Apps_can_demand_a_fresh_sign_in(string name, string value)
    {
        var user = await server.CreateUserAsync();
        await _browser.SignInAsync(user.Email!);
        await Task.Delay(1100);
        var challenge = await _browser.GetAsync(AuthorizeUrl(new() { [name] = value }));
        challenge.RedirectsTo("https://login.test/account/login");

        var signedIn = await _browser.SignInAsync(user.Email!, page: challenge.Headers.Location!.PathAndQuery);
        var callback = CallbackParameters(await _browser.GetAsync(signedIn.Headers.Location!.OriginalString));
        Assert.Contains("code", callback);
    }

    [Fact]
    public async Task Only_an_app_the_user_signed_in_to_can_sign_them_out()
    {
        var (_, tokens) = await SignInAndGetTokensAsync();
        (await _browser.GetAsync("/connect/logout")).RedirectsTo("/account/logout");
        Assert.True(await _browser.IsSignedInAsync());

        var url = QueryHelpers.AddQueryString("/connect/logout", new Dictionary<string, string?>
        {
            ["id_token_hint"] = Text(tokens, "id_token"),
            ["post_logout_redirect_uri"] = "https://app.test/signed-out",
        });
        (await _browser.GetAsync(url)).RedirectsTo("https://app.test/signed-out");
        Assert.False(await _browser.IsSignedInAsync());
    }

    [Fact]
    public async Task Cleaning_up_tokens_runs_and_keeps_current_ones()
    {
        var (_, tokens) = await SignInAndGetTokensAsync();
        await ExpiredTokenCleanup.PruneAsync(
            server.Services.GetRequiredService<IServiceScopeFactory>(), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(Text(tokens, "refresh_token"))).StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_signs_out_other_devices_only()
    {
        await using var ownServer = new LoginServerFactory();
        // Check on every request instead of once a minute.
        ownServer.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value.ValidationInterval = TimeSpan.Zero;
        var user = await ownServer.CreateUserAsync();
        var (here, elsewhere) = (ownServer.CreateBrowser(), ownServer.CreateBrowser());
        await here.SignInAsync(user.Email!);
        await elsewhere.SignInAsync(user.Email!);
        Assert.True(await elsewhere.IsSignedInAsync());

        await here.SubmitAsync("/account/change-password", new()
        {
            ["CurrentPassword"] = LoginServerFactory.Password,
            ["NewPassword"] = "a different long phrase",
        });
        Assert.True(await here.IsSignedInAsync());
        Assert.False(await elsewhere.IsSignedInAsync());

        // The original sign-in time survives, so apps that set a generous max_age don't ask again.
        CallbackParameters(await here.GetAsync(AuthorizeUrl(new() { ["max_age"] = "3600" })));
    }
}
