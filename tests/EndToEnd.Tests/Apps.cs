using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using LoginServer.Data;
using LoginServer.Email;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

[assembly: AssemblyFixture(typeof(EndToEnd.Tests.Apps))]
[assembly: EndToEnd.Tests.NoPageErrors]

namespace EndToEnd.Tests;

/// <summary>
/// Runs every app on real HTTPS ports, plus a real browser to drive them. All tests share one copy.
/// </summary>
public sealed class Apps : IAsyncLifetime
{
    public const string Password = "correct horse battery";
    private const int PhoneWidth = 375;

    private readonly X509Certificate2 _certificate = CreateCertificate();
    private readonly string _loginDatabase = LoginServer.Tests.TestDatabase.NewConnectionString();
    private LoginApp? _login;
    private SampleWebApp? _sample;
    private RecipesApp? _recipes;
    private WorkoutsApp? _workouts;
    private CalendarApp? _calendar;
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public string LoginUrl { get; } = $"https://localhost:{FreePort()}";
    public string SampleUrl { get; } = $"https://localhost:{FreePort()}";
    public string RecipesUrl { get; } = $"https://localhost:{FreePort()}";
    public string WorkoutsUrl { get; } = $"https://localhost:{FreePort()}";
    public string CalendarUrl { get; } = $"https://localhost:{FreePort()}";
    public Mailbox Mailbox { get; } = new();

    public async ValueTask InitializeAsync()
    {
        Start(_login = new LoginApp(this), LoginUrl);
        Start(_sample = new SampleWebApp(this), SampleUrl);
        Start(_recipes = new RecipesApp(this), RecipesUrl);
        Start(_workouts = new WorkoutsApp(this), WorkoutsUrl);
        Start(_calendar = new CalendarApp(this), CalendarUrl);

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new()
        {
            // Uses the installed Edge, so nothing extra is downloaded. Set to "chrome" to use Chrome.
            Channel = Environment.GetEnvironmentVariable("E2E_BROWSER") ?? "msedge",
        });
    }

    /// <summary>A separate browser profile, like a new device.</summary>
    public async Task<IPage> NewPageAsync(bool phone = false)
    {
        var context = await _browser!.NewContextAsync(new()
        {
            IgnoreHTTPSErrors = true,
            IsMobile = phone,
            ViewportSize = phone ? new() { Width = PhoneWidth, Height = 812 } : null,
        });
        context.SetDefaultTimeout(15_000);
        NoPageErrorsAttribute.Watch(context);
        return await context.NewPageAsync();
    }

    /// <summary>Creates an account with a username for Ada Lovelace, and returns its email address.</summary>
    public async Task<string> RegisterAsync(IPage page)
    {
        await page.GotoAsync($"{LoginUrl}/account/register");
        var email = await FillInRegistrationAsync(page);
        await using var scope = _login!.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LoginDbContext>().Users.Where(user => user.Email == email)
            .ExecuteUpdateAsync(user => user.SetProperty(u => u.Handle, NewUsername()));
        return email;
    }

    public static string NewUsername() => $"ada-{Guid.NewGuid():N}"[..30];

    /// <summary>Creates an account from a sign-up page that is already open. It has no username yet.</summary>
    public async Task<string> FillInRegistrationAsync(IPage page)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        await page.GetByLabel("Name").FillAsync("Ada Lovelace");
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByLabel("Password").FillAsync(Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Check your email" })).ToBeVisibleAsync();

        await page.GotoAsync(await Mailbox.WaitForLinkAsync(email, "Confirm your email"));
        await page.GetByLabel("Password").FillAsync(Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Confirm email" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Your email is confirmed");
        return email;
    }

    public static readonly string[] Weekdays =
        ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

    /// <summary>Chooses the same day template for the whole week, so that a test doesn't depend on which day it is.</summary>
    public static async Task FillWeekAsync(IPage page, string title)
    {
        foreach (var weekday in Weekdays)
        {
            // Waits until it is saved, because opening another page right away could cancel that.
            await page.RunAndWaitForResponseAsync(
                () => page.GetByLabel(weekday, new() { Exact = true }).SelectOptionAsync(title),
                answer => answer.Request.Method == "PUT" && answer.Url.Contains("/api/program/weeks/", StringComparison.Ordinal));
        }
    }

    /// <summary>Signs in someone new to the workout app, and waits for its start page.</summary>
    public async Task SignInToWorkoutsAsync(IPage page)
    {
        var email = await RegisterAsync(page);
        await page.GotoAsync($"{WorkoutsUrl}/sign-in");
        await SignInAsync(page, email);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your workouts" })).ToBeVisibleAsync();
    }

    /// <summary>Signs in someone new who does the same workout, with two movements, on every day of the week.</summary>
    public async Task SignInWithFullWeekAsync(IPage page)
    {
        await SignInToWorkoutsAsync(page);
        await page.GotoAsync($"{WorkoutsUrl}/days/new");
        await page.GetByLabel("Title").FillAsync("Push A");
        await page.GetByLabel("Movement 1", new() { Exact = true }).FillAsync("Test Press");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("Test Dips");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save day template" }).ClickAsync();
        await FillWeekAsync(page, "Push A");
    }

    /// <summary>Fills in everything that a new goal asks for, apart from the goal itself.</summary>
    public static async Task FillInGoalAsync(IPage page)
    {
        await page.GetByLabel("Height (feet)").FillAsync("5");
        await page.GetByLabel("Height (inches)").FillAsync("10");
        await page.GetByLabel("Weight (lb)").FillAsync("176.5");
        await page.GetByLabel("Year of birth").FillAsync("1990");
        await page.GetByLabel("Activity").SelectOptionAsync("Moderate");
        await page.GetByLabel("Formula for calories").SelectOptionAsync("Average");
        await page.GetByLabel("I'm 18 or older").CheckAsync();
        await page.GetByLabel("I agree").CheckAsync();
    }

    /// <summary>
    /// Plans one set of 5 of both movements of today's workout. Logs it a week and two weeks ago, with too few reps of the
    /// second one. The workout has to be on this day of the week in a program of one week.
    /// </summary>
    public async Task LogTwoRoundsAsync(IPage page, string secondMovement)
    {
        async Task PressAsync(string button) => await page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();

        await page.GotoAsync($"{WorkoutsUrl}/program");
        await page.GetByRole(AriaRole.Link, new() { Name = $"Set the numbers for {DateTime.Today.DayOfWeek}" }).ClickAsync();
        for (var movement = 0; movement < 2; movement++)
        {
            await page.GetByLabel("Sets").Nth(movement).FillAsync("1");
            await page.GetByLabel("Reps from").Nth(movement).FillAsync("5");
        }

        await PressAsync("Save numbers");
        await Assertions.Expect(page.GetByLabel("Monday", new() { Exact = true })).ToBeVisibleAsync();
        foreach (var daysAgo in new[] { 14, 7 })
        {
            await page.GotoAsync($"{WorkoutsUrl}/workouts/new");
            await page.GetByLabel("Date", new() { Exact = true }).FillAsync($"{DateTime.Today.AddDays(-daysAgo):yyyy-MM-dd}");
            await PressAsync($"Change {secondMovement}");
            await page.GetByLabel("Set 1: reps").FillAsync("4");
            await PressAsync("Save workout");
            await Assertions.Expect(page.GetByText($"{secondMovement}: 1 set of 4")).ToBeVisibleAsync();
        }
    }

    /// <summary>Fills in the login server's sign-in page.</summary>
    public static async Task SignInAsync(IPage page, string email, string password = Password)
    {
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByLabel("Password").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
    }

    /// <summary>Adds a small recipe from the recipe app's dashboard, and waits for its page.</summary>
    public static async Task AddRecipeAsync(IPage page, string title, string ingredient = "Tomatoes", string amount = "", string servings = "")
    {
        await page.GetByRole(AriaRole.Link, new() { Name = "Add a recipe" }).ClickAsync();
        // The dashboard's search also has a title, so wait for the form.
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Add a recipe" })).ToBeVisibleAsync();
        await page.GetByLabel("Title").FillAsync(title);
        await page.GetByRole(AriaRole.Group, new() { Name = "Ingredient 1" }).GetByLabel("Name").FillAsync(ingredient);
        await page.GetByLabel("Amount", new() { Exact = true }).FillAsync(amount);
        await page.GetByLabel("Servings").FillAsync(servings);
        await page.GetByLabel("Step 1").First.FillAsync("Simmer.");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true })).ToBeVisibleAsync();
    }

    // Without a viewport setting, or with content that is too wide, phones zoom out and the text becomes tiny.
    public static async Task FitsPhoneAsync(IPage page) =>
        Assert.Equal(PhoneWidth, await page.EvaluateAsync<int>("window.innerWidth"));

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null) await _browser.DisposeAsync();
        _playwright?.Dispose();
        if (_calendar is not null) await _calendar.DisposeAsync();
        if (_workouts is not null) await _workouts.DisposeAsync();
        if (_recipes is not null) await _recipes.DisposeAsync();
        if (_sample is not null) await _sample.DisposeAsync();
        if (_login is not null) await _login.DisposeAsync();
        _certificate.Dispose();
    }

    private void Start<T>(WebApplicationFactory<T> app, string url)
        where T : class
    {
        app.UseKestrel(server => server.Listen(
            IPAddress.Loopback, new Uri(url).Port, listen => listen.UseHttps(_certificate)));
        app.StartServer();
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        // Windows can only serve HTTPS with a key that has been exported and loaded again.
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }

    private sealed class LoginApp(Apps apps) : WebApplicationFactory<ApplicationUser>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Login", apps._loginDatabase);
            builder.UseSetting("LoginServer:PublicUrl", apps.LoginUrl);
            builder.UseSetting("LoginServer:AccountPostsPerMinute", "10000");
            AddClient(builder, 0, "sample-app", apps.SampleUrl, "/me");
            AddClient(builder, 1, "recipes", apps.RecipesUrl, "/sign-in");
            AddClient(builder, 2, "workouts", apps.WorkoutsUrl, "/sign-in");
            AddClient(builder, 3, "calendar", apps.CalendarUrl, "/sign-in");
            builder.UseSetting("LoginServer:Services:0", "workouts-api");
            builder.UseSetting("LoginServer:Clients:3:Services:0", "workouts-api");
            builder.ConfigureTestServices(services => services.AddSingleton<IEmailTransport>(apps.Mailbox));
        }

        private static void AddClient(IWebHostBuilder builder, int index, string clientId, string url, string signInPath)
        {
            var client = $"LoginServer:Clients:{index}";
            builder.UseSetting($"{client}:ClientId", clientId);
            builder.UseSetting($"{client}:DisplayName", clientId);
            builder.UseSetting($"{client}:ClientSecret", "test-client-secret");
            builder.UseSetting($"{client}:SignInUrl", $"{url}{signInPath}");
            builder.UseSetting($"{client}:RedirectUris:0", $"{url}/signin-oidc");
            builder.UseSetting($"{client}:PostLogoutRedirectUris:0", $"{url}/signout-callback-oidc");
        }
    }

    private sealed class SampleWebApp(Apps apps) : ClientApp<SampleApp.AppMarker>(apps, "sample-app");

    private sealed class RecipesApp(Apps apps) : AppWithDatabase<Recipes.AppMarker>(apps, "recipes", "Recipes");

    private sealed class WorkoutsApp(Apps apps) : AppWithDatabase<Workouts.AppMarker>(apps, "workouts", "Workouts");

    private sealed class CalendarApp(Apps apps) : AppWithDatabase<Calendar.AppMarker>(apps, "calendar", "Calendar")
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("Workouts:Url", Apps.WorkoutsUrl);
            builder.UseSetting("Google:ClientId", "test-google");
            builder.UseSetting("Google:ClientSecret", "test-google-secret");
            builder.ConfigureTestServices(services =>
            {
                services.Configure<OAuthOptions>(
                    Calendar.GoogleEndpoints.Google, options => options.BackchannelHttpHandler = new Google());
                services.AddHttpClient(Calendar.GoogleEndpoints.Google).ConfigurePrimaryHttpMessageHandler(() => new Google());
            });
        }
    }

    /// <summary>Gives the calendar access to two calendars with one event of today each, and withdraws it, in place of Google.</summary>
    private sealed class Google : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""
                    {
                        "access_token": "access", "refresh_token": "refresh", "scope": "https://www.googleapis.com/auth/calendar.events.readonly https://www.googleapis.com/auth/calendar.calendarlist.readonly",
                        "items": {{(request.RequestUri!.AbsolutePath.EndsWith("/calendarList", StringComparison.Ordinal)
                            ? """[{ "id": "ada@example.com", "summary": "Ada", "primary": true }, { "id": "family", "summary": "Family" }]"""
                            : Event(request.RequestUri.AbsolutePath.Contains("/family/", StringComparison.Ordinal) ? "Dinner" : "Dentist"))}}
                    }
                    """, null, "application/json"),
            });

        private static string Event(string title) => $$"""
            [{
                "summary": "{{title}}", "htmlLink": "https://www.google.com/calendar/event?eid=1",
                "start": { "date": "{{DateTime.Today:yyyy-MM-dd}}" }, "end": { "date": "{{DateTime.Today.AddDays(1):yyyy-MM-dd}}" }
            }]
            """;
    }

    /// <summary>An app with its own empty database.</summary>
    private abstract class AppWithDatabase<T>(Apps apps, string clientId, string connectionName) : ClientApp<T>(apps, clientId)
        where T : class
    {
        private readonly string _connectionString = LoginServer.Tests.TestDatabase.NewConnectionString();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting($"ConnectionStrings:{connectionName}", _connectionString);
        }
    }

    /// <summary>An app that signs people in through the login server.</summary>
    private abstract class ClientApp<T>(Apps apps, string clientId) : WebApplicationFactory<T>
        where T : class
    {
        protected Apps Apps { get; } = apps;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Login:Authority", Apps.LoginUrl);
            builder.UseSetting("Login:ClientId", clientId);
            builder.UseSetting("Login:ClientSecret", "test-client-secret");
            builder.ConfigureTestServices(services =>
            {
                services.Configure<OpenIdConnectOptions>(
                    OpenIdConnectDefaults.AuthenticationScheme, options => options.BackchannelHttpHandler = TrustTestCertificate());
                services.Configure<JwtBearerOptions>(
                    JwtBearerDefaults.AuthenticationScheme, options => options.BackchannelHttpHandler = TrustTestCertificate());
                services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(TrustTestCertificate));
            });
        }

        // Trust only the certificate made for this test run.
        private HttpClientHandler TrustTestCertificate() => new()
        {
            ServerCertificateCustomValidationCallback = (_, certificate, _, _) => certificate?.Thumbprint == Apps._certificate.Thumbprint,
        };
    }
}

public sealed class Mailbox : IEmailTransport
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public async Task<string> WaitForLinkAsync(string to, string subject)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (_messages.LastOrDefault(m => m.To == to && m.Subject == subject) is { } message)
            {
                return message.Body.Split('\n').First(line => line.StartsWith("https://", StringComparison.Ordinal));
            }

            await Task.Delay(25);
        }

        throw new TimeoutException($"No '{subject}' email arrived for {to}.");
    }
}
