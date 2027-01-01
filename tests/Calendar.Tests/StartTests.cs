using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace LifeSync.Tests;

/// <summary>What the calendar and the workout app both do.</summary>
/// <typeparam name="T">A class in the app.</typeparam>
/// <param name="app">The app.</param>
/// <param name="name">What the app is called in the browser tab.</param>
public abstract class StartTests<T>(AppFactory<T> app, string name)
    where T : class
{
    protected AppFactory<T> App { get; } = app;

    [Fact]
    public async Task Everyone_gets_the_app_at_its_start_page()
    {
        var response = await App.SignedOut().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"<title>{name}</title>", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/api/no-such-address")]
    public async Task Addresses_that_do_not_exist_are_not_found(string address) =>
        Assert.Equal(HttpStatusCode.NotFound, (await App.SignedIn().GetAsync(address)).StatusCode);

    [Fact]
    public async Task The_app_knows_who_is_signed_in()
    {
        Assert.Null(await UsernameAsync(App.SignedOut()));
        Assert.StartsWith("ada-", await UsernameAsync(App.SignedIn()), StringComparison.Ordinal);
    }

    private static async Task<string?> UsernameAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<JsonObject>("/api/me"))!["username"]?.GetValue<string>();
}
