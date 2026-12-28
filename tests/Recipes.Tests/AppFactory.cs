using System.Security.Claims;
using LoginServer.Tests;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LifeSync.Tests;

/// <summary>Runs a real app in memory with its own empty database, and without a login server.</summary>
/// <typeparam name="T">A class in the app.</typeparam>
/// <param name="connectionName">What the app's settings call the connection to its database.</param>
public abstract class AppFactory<T>(string connectionName) : WebApplicationFactory<T>
    where T : class
{
    public string ConnectionString { get; } = TestDatabase.NewConnectionString();

    /// <summary>Does what the app does when someone signs in.</summary>
    protected abstract Task SavePersonAsync(IServiceProvider services, Guid id, string username);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting($"ConnectionStrings:{connectionName}", ConnectionString);
        builder.UseSetting("Login:Authority", "https://login.test");
        builder.UseSetting("Login:ClientId", "test-app");
        builder.UseSetting("Login:ClientSecret", "test-client-secret");
    }

    public HttpClient SignedOut() => CreateClient(new()
    {
        BaseAddress = new Uri("https://app.test"),
        AllowAutoRedirect = false,
    });

    /// <summary>A new person, with the same cookie that the app makes after a real sign-in.</summary>
    public HttpClient SignedIn()
    {
        var (id, username) = (Guid.CreateVersion7(), $"ada-{Guid.NewGuid():N}"[..30]);
        using (var scope = Services.CreateScope())
        {
            SavePersonAsync(scope.ServiceProvider, id, username).GetAwaiter().GetResult();
        }

        return SignedInAs(new("sub", id.ToString()), new("preferred_username", username));
    }

    public HttpClient SignedInAs(params Claim[] claims)
    {
        const string scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var person = new ClaimsPrincipal(new ClaimsIdentity(claims, scheme));
        var cookie = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);
        var value = cookie.TicketDataFormat.Protect(new AuthenticationTicket(person, scheme));

        var http = SignedOut();
        http.DefaultRequestHeaders.Add("Cookie", $"{cookie.Cookie.Name}={value}");
        return http;
    }
}
