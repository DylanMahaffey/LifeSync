using System.Security.Cryptography.X509Certificates;
using LoginServer.Accounts;
using LoginServer.Data;
using LoginServer.Email;
using LoginServer.Hosting;
using LoginServer.OpenId;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

var builder = WebApplication.CreateBuilder(args);
var testing = builder.Environment.IsEnvironment("Testing");
var local = testing || builder.Environment.IsDevelopment();

var section = builder.Configuration.GetSection(LoginServerOptions.Section);
builder.Services.Configure<LoginServerOptions>(section);
var options = section.Get<LoginServerOptions>()
    ?? throw new InvalidOperationException("The LoginServer configuration section is missing.");
if (options.PublicUrl is not { IsAbsoluteUri: true, Scheme: "https" })
{
    throw new InvalidOperationException("LoginServer:PublicUrl must be an absolute https address.");
}

options.CheckServices();

// Database
var connectionString = builder.Configuration.GetConnectionString("Login")
    ?? throw new InvalidOperationException("ConnectionStrings:Login is missing.");
builder.Services.AddDbContext<LoginDbContext>(db => db.UseNpgsql(connectionString).UseOpenIddict());

// Keys that protect cookies, email links and stored MFA secrets
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("LoginServer");
if (options.DataProtectionKeysPath is { } keysPath)
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}
else if (!local)
{
    throw new InvalidOperationException("LoginServer:DataProtectionKeysPath is required outside development.");
}

// Accounts
builder.Services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(identity =>
    {
        // Length matters more than forced symbols and digits.
        identity.Password.RequiredLength = 12;
        identity.Password.RequiredUniqueChars = 5;
        identity.Password.RequireDigit = false;
        identity.Password.RequireLowercase = false;
        identity.Password.RequireUppercase = false;
        identity.Password.RequireNonAlphanumeric = false;
        identity.Lockout.MaxFailedAccessAttempts = 5;
        identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        identity.User.RequireUniqueEmail = true;
        identity.SignIn.RequireConfirmedEmail = true;
    })
    .AddEntityFrameworkStores<LoginDbContext>()
    .AddUserStore<ProtectedUserStore>()
    .AddSignInManager<LoginSignInManager>()
    .AddPasswordValidator<PersonalInfoPasswordValidator>()
    .AddDefaultTokenProviders();
builder.Services.Configure<PasswordHasherOptions>(hasher => hasher.IterationCount = 210_000);
builder.Services.Configure<DataProtectionTokenProviderOptions>(tokens => tokens.TokenLifespan = TimeSpan.FromHours(2));
// How soon other browsers are signed out after a password or MFA change.
builder.Services.Configure<SecurityStampValidatorOptions>(stamp => stamp.ValidationInterval = TimeSpan.FromMinutes(1));
builder.Services.ConfigureAll<CookieAuthenticationOptions>(cookie =>
{
    cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    cookie.Cookie.HttpOnly = true;
});
builder.Services.ConfigureApplicationCookie(cookie =>
{
    cookie.Cookie.Name = "__Host-login";
    cookie.Cookie.SameSite = SameSiteMode.Lax;
    cookie.ExpireTimeSpan = TimeSpan.FromDays(7);
    cookie.LoginPath = "/account/login";
    cookie.LogoutPath = "/account/logout";
    cookie.ReturnUrlParameter = "returnUrl";
});
builder.Services.AddAntiforgery(antiforgery => antiforgery.Cookie.SecurePolicy = CookieSecurePolicy.Always);
builder.Services.AddScoped<AccountSecurity>();
builder.Services.AddScoped<AccountEmails>();
builder.Services.AddSingleton<SourceApp>();

// Email
if (options.Smtp is not null)
{
    builder.Services.AddSingleton<IEmailTransport, SmtpEmailTransport>();
}
else if (local)
{
    builder.Services.AddSingleton<IEmailTransport, ConsoleEmailTransport>();
}
else
{
    throw new InvalidOperationException("LoginServer:Smtp is required outside development.");
}

builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddSingleton<IEmailQueue>(services => services.GetRequiredService<EmailQueue>());
builder.Services.AddHostedService(services => services.GetRequiredService<EmailQueue>());

// OpenID Connect
builder.Services.AddOpenIddict()
    .AddCore(core => core.UseEntityFrameworkCore().UseDbContext<LoginDbContext>())
    .AddServer(server =>
    {
        server.SetIssuer(options.PublicUrl)
            .SetAuthorizationEndpointUris("connect/authorize")
            .SetTokenEndpointUris("connect/token")
            .SetUserInfoEndpointUris("connect/userinfo")
            .SetEndSessionEndpointUris("connect/logout")
            .SetRevocationEndpointUris("connect/revoke");

        server.AllowAuthorizationCodeFlow().AllowRefreshTokenFlow().RequireProofKeyForCodeExchange();
        server.Configure(settings => settings.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain));
        server.RegisterScopes([Scopes.Email, Scopes.Profile, .. options.Services]);
        server.SetAccessTokenLifetime(TimeSpan.FromMinutes(15)).SetRefreshTokenLifetime(TimeSpan.FromDays(14));

        // Signed but not encrypted, so the service that a token is for can validate it with the public key.
        server.DisableAccessTokenEncryption();

        if (testing)
        {
            server.AddEphemeralSigningKey().AddEphemeralEncryptionKey();
        }
        else if (local)
        {
            server.AddDevelopmentSigningCertificate().AddDevelopmentEncryptionCertificate();
        }
        else
        {
            server.AddSigningCertificate(LoadCertificate(options.SigningCertificate, "SigningCertificate"))
                .AddEncryptionCertificate(LoadCertificate(options.EncryptionCertificate, "EncryptionCertificate"));
        }

        server.UseAspNetCore()
            .EnableAuthorizationEndpointPassthrough()
            .EnableTokenEndpointPassthrough()
            .EnableUserInfoEndpointPassthrough()
            .EnableEndSessionEndpointPassthrough();
    });
builder.Services.AddScoped<ClientSeeder>();
builder.Services.AddHostedService<ExpiredTokenCleanup>();

// Web
builder.Services.AddRequestLimits(options);
builder.Services.AddHealthChecks().AddDbContextCheck<LoginDbContext>();
builder.Services.AddRazorPages(pages =>
{
    pages.Conventions.AuthorizePage("/Account/Profile");
    pages.Conventions.AuthorizePage("/Account/Username");
    pages.Conventions.AuthorizePage("/Account/ChangePassword");
    pages.Conventions.AuthorizePage("/Account/Mfa");
});

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    if (local)
    {
        // Elsewhere, migrations are a deliberate deployment step.
        await scope.ServiceProvider.GetRequiredService<LoginDbContext>().Database.MigrateAsync();
    }

    await scope.ServiceProvider.GetRequiredService<ClientSeeder>().SeedAsync();
}

app.UseSecurityHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health");
app.MapOpenIdEndpoints();
app.MapRazorPages();
app.MapFallbackToPage("/NotFound");
app.MapGet("/", () => Results.Redirect("/account/profile"));
app.Run();

static X509Certificate2 LoadCertificate(CertificateOptions? certificate, string name) =>
    certificate is null
        ? throw new InvalidOperationException($"LoginServer:{name} is required outside development.")
        : X509CertificateLoader.LoadPkcs12FromFile(certificate.Path, certificate.Password);
