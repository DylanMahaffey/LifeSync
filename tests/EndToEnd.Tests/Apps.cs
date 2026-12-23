using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using LoginServer.Data;
using LoginServer.Email;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace EndToEnd.Tests;

/// <summary>Runs the login server and sample app on real HTTPS ports, plus a real browser to drive them.</summary>
public sealed class Apps : IAsyncLifetime
{
    public const int PhoneWidth = 375;

    private readonly X509Certificate2 _certificate = CreateCertificate();
    private readonly string _connectionString = LoginServer.Tests.TestDatabase.NewConnectionString();
    private LoginApp? _login;
    private SampleWebApp? _sample;
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public string LoginUrl { get; } = $"https://localhost:{FreePort()}";
    public string SampleUrl { get; } = $"https://localhost:{FreePort()}";
    public Mailbox Mailbox { get; } = new();

    public async ValueTask InitializeAsync()
    {
        _login = new LoginApp(this);
        _login.UseKestrel(server => server.Listen(
            IPAddress.Loopback, new Uri(LoginUrl).Port, listen => listen.UseHttps(_certificate)));
        _login.StartServer();
        _sample = new SampleWebApp(this);
        _sample.UseKestrel(server => server.Listen(
            IPAddress.Loopback, new Uri(SampleUrl).Port, listen => listen.UseHttps(_certificate)));
        _sample.StartServer();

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
        return await context.NewPageAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null) await _browser.DisposeAsync();
        _playwright?.Dispose();
        if (_sample is not null) await _sample.DisposeAsync();
        if (_login is not null) await _login.DisposeAsync();
        _certificate.Dispose();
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
            builder.UseSetting("ConnectionStrings:Login", apps._connectionString);
            builder.UseSetting("LoginServer:PublicUrl", apps.LoginUrl);
            builder.UseSetting("LoginServer:AccountPostsPerMinute", "10000");
            builder.UseSetting("LoginServer:Clients:0:ClientId", "sample-app");
            builder.UseSetting("LoginServer:Clients:0:DisplayName", "Sample app");
            builder.UseSetting("LoginServer:Clients:0:ClientSecret", "test-client-secret");
            builder.UseSetting("LoginServer:Clients:0:RedirectUris:0", $"{apps.SampleUrl}/signin-oidc");
            builder.UseSetting("LoginServer:Clients:0:PostLogoutRedirectUris:0", $"{apps.SampleUrl}/signout-callback-oidc");
            builder.ConfigureTestServices(services => services.AddSingleton<IEmailTransport>(apps.Mailbox));
        }
    }

    private sealed class SampleWebApp(Apps apps) : WebApplicationFactory<SampleApp.AppMarker>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Login:Authority", apps.LoginUrl);
            builder.UseSetting("Login:ClientId", "sample-app");
            builder.UseSetting("Login:ClientSecret", "test-client-secret");
            builder.ConfigureTestServices(services => services.Configure<OpenIdConnectOptions>(
                OpenIdConnectDefaults.AuthenticationScheme,
                options => options.BackchannelHttpHandler = new HttpClientHandler
                {
                    // Trust only the certificate made for this test run.
                    ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
                        certificate?.Thumbprint == apps._certificate.Thumbprint,
                }));
        }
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
