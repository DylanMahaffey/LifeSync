using System.Security.Claims;
using LoginServer.Tests;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Recipes.Tests;

/// <summary>Runs the real recipe app in memory with its own empty database, and without a login server.</summary>
public class RecipesFactory : WebApplicationFactory<AppMarker>
{
    private readonly string _connectionString = TestDatabase.NewConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Recipes", _connectionString);
        builder.UseSetting("Login:Authority", "https://login.test");
        builder.UseSetting("Login:ClientId", "recipes");
        builder.UseSetting("Login:ClientSecret", "test-client-secret");
    }

    public HttpClient SignedOut() => CreateClient(new()
    {
        BaseAddress = new Uri("https://recipes.test"),
        AllowAutoRedirect = false,
    });

    /// <summary>A new person, with the same cookie that the app makes after a real sign-in.</summary>
    public HttpClient SignedIn()
    {
        const string scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var person = new ClaimsPrincipal(new ClaimsIdentity([new("sub", Guid.CreateVersion7().ToString())], scheme));
        var cookie = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);
        var value = cookie.TicketDataFormat.Protect(new AuthenticationTicket(person, scheme));

        var http = SignedOut();
        http.DefaultRequestHeaders.Add("Cookie", $"{cookie.Cookie.Name}={value}");
        return http;
    }
}
