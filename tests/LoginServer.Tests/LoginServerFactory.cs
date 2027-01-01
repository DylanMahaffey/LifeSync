using System.Collections.Concurrent;
using System.Globalization;
using LoginServer.Accounts;
using LoginServer.Data;
using LoginServer.Email;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LoginServer.Tests;

/// <summary>Runs the real server in memory with its own empty database and a captured mailbox.</summary>
public class LoginServerFactory : WebApplicationFactory<ApplicationUser>
{
    public const string Password = "correct horse battery";
    public const string ClientSecret = "test-client-secret";
    public const string SignInUrl = "https://app.test/sign-in";
    public const string RedirectUri = "https://app.test/signin-oidc";

    public const string LoginUrl = "https://login.test/";
    public const string WorkoutsService = "workouts-api";
    public const string RecipesService = "recipes-api";

    private readonly string _connectionString = TestDatabase.NewConnectionString();

    public Mailbox Mailbox { get; } = new();
    public int AccountPostsPerMinute { get; init; } = 10_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Login", _connectionString);
        builder.UseSetting("LoginServer:PublicUrl", "https://login.test");
        builder.UseSetting("LoginServer:AccountPostsPerMinute", AccountPostsPerMinute.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("LoginServer:Clients:0:ClientId", "web");
        builder.UseSetting("LoginServer:Clients:0:DisplayName", "Web");
        builder.UseSetting("LoginServer:Clients:0:ClientSecret", ClientSecret);
        builder.UseSetting("LoginServer:Clients:0:SignInUrl", SignInUrl);
        builder.UseSetting("LoginServer:Clients:0:RedirectUris:0", RedirectUri);
        builder.UseSetting("LoginServer:Clients:0:PostLogoutRedirectUris:0", "https://app.test/signed-out");
        builder.UseSetting("LoginServer:Clients:0:Services:0", WorkoutsService);
        builder.UseSetting("LoginServer:Clients:0:Services:1", RecipesService);
        builder.UseSetting("LoginServer:Services:0", WorkoutsService);
        builder.UseSetting("LoginServer:Services:1", RecipesService);
        builder.UseSetting("LoginServer:Clients:1:ClientId", "mobile");
        builder.UseSetting("LoginServer:Clients:1:DisplayName", "Mobile");
        builder.UseSetting("LoginServer:Clients:1:Native", "true");
        builder.UseSetting("LoginServer:Clients:1:RedirectUris:0", "com.example.app:/callback");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailTransport>(Mailbox);
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            // Real password hashing is slow by design; the tests create many users.
            services.Configure<PasswordHasherOptions>(hasher => hasher.IterationCount = 1_000);
        });
    }

    public Browser CreateBrowser() => new(CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://login.test"),
        AllowAutoRedirect = false,
    }));

    public async Task<ApplicationUser> CreateUserAsync(string? email = null, bool confirmed = true, bool hasUsername = true)
    {
        email ??= $"{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            Handle = hasUsername ? NewUsername() : null,
            DisplayName = "Ada Lovelace",
            EmailConfirmed = confirmed,
        };
        await using var scope = Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
            .CreateAsync(user, Password);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(e => e.Description)));
        return user;
    }

    public static string NewUsername() => $"ada-{Guid.NewGuid():N}"[..Usernames.Longest];

    public async Task<T> WithUserAsync<T>(
        ApplicationUser user, Func<UserManager<ApplicationUser>, ApplicationUser, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await action(users, (await users.FindByIdAsync(user.Id.ToString()))!);
    }

    /// <summary>Turns MFA on directly and returns the authenticator key and one recovery code.</summary>
    public Task<(string Key, string RecoveryCode)> EnableMfaAsync(ApplicationUser user) =>
        WithUserAsync(user, async (users, current) =>
        {
            await users.ResetAuthenticatorKeyAsync(current);
            await users.SetTwoFactorEnabledAsync(current, true);
            var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(current, 1);
            return ((await users.GetAuthenticatorKeyAsync(current))!, codes!.Single());
        });
}

public class Mailbox : IEmailTransport
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public int Count(string to) => _messages.Count(m => m.To == to);

    public async Task<EmailMessage> WaitForAsync(string to, string subject)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (_messages.LastOrDefault(m => m.To == to && m.Subject == subject) is { } message)
            {
                return message;
            }

            await Task.Delay(25);
        }

        throw new TimeoutException($"No '{subject}' email arrived for {to}.");
    }

    /// <summary>The path and query of the first link in the message.</summary>
    public static string LinkIn(EmailMessage message) =>
        new Uri(message.Body.Split('\n').First(line => line.StartsWith("https://", StringComparison.Ordinal))).PathAndQuery;
}
