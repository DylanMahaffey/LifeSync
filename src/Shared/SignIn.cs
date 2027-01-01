using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LifeSync;

/// <summary>
/// Signs people in through the login server. The app remembers them with a cookie that scripts can't read, so tokens never
/// reach the page.
/// </summary>
public static class SignIn
{
    /// <summary>Uses the settings Login:Authority, Login:ClientId and Login:ClientSecret.</summary>
    /// <param name="builder">The app.</param>
    /// <param name="cookieName">Different for each app. Browsers only accept a name that starts with "__Host-" over HTTPS.</param>
    /// <param name="savePersonAsync">
    /// Keeps a copy of the person's ID and username, each time someone signs in. An app that stores nothing leaves it out.
    /// </param>
    public static void AddSignIn(
        this WebApplicationBuilder builder,
        string cookieName,
        Func<IServiceProvider, Guid, string, CancellationToken, Task>? savePersonAsync = null)
    {
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = cookieName;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Events.OnValidatePrincipal = context =>
                {
                    // Someone who signed in before there were usernames has to sign in again.
                    if (!context.Principal!.HasClaim(claim => claim.Type == "preferred_username"))
                    {
                        context.RejectPrincipal();
                    }

                    return Task.CompletedTask;
                };
            })
            .AddOpenIdConnect(options =>
            {
                LoginSettings(builder.Configuration).Bind(options);
                options.ResponseType = "code";
                options.ResponseMode = "query";
                options.SaveTokens = true; // Lets sign-out identify the user to the login server.
                options.GetClaimsFromUserInfoEndpoint = true;
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "name";
                options.Events.OnTicketReceived = context =>
                {
                    var person = context.Principal!;
                    return savePersonAsync?.Invoke(context.HttpContext.RequestServices, person.GetId(),
                        person.FindFirstValue("preferred_username")!, context.HttpContext.RequestAborted) ?? Task.CompletedTask;
                };
                options.Events.OnRemoteFailure = context =>
                {
                    // For example, the sign-in page was left open too long. The failure is already in the log.
                    context.Response.Redirect("/");
                    context.HandleResponse();
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorization();
    }

    /// <summary>The ID that the login server gave to someone who is signed in. It never changes.</summary>
    public static Guid GetId(this ClaimsPrincipal person) => Guid.Parse(person.FindFirstValue("sub")!);

    /// <summary>Adds the addresses for signing in and out, for creating an account, and for asking who is signed in.</summary>
    public static void MapSignIn(this WebApplication app)
    {
        var login = LoginSettings(app.Configuration);

        // Anyone may ask. Both are null for someone who isn't signed in.
        app.MapGet("/api/me", (ClaimsPrincipal user) => new
        {
            user.Identity?.Name,
            Username = user.FindFirstValue("preferred_username"),
        });

        app.MapGet("/sign-in", () => Results.Challenge(
            new AuthenticationProperties { RedirectUri = "/" }, [OpenIdConnectDefaults.AuthenticationScheme]));

        app.MapGet("/create-account", () => Results.Redirect($"{login["Authority"]}/account/register?app={login["ClientId"]}"));

        // The SameSite=Lax cookie isn't sent with posts from other sites, so they can't trigger this.
        app.MapPost("/sign-out", (ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true
            ? Results.SignOut(new AuthenticationProperties { RedirectUri = "/" },
                [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme])
            : Results.Redirect("/"));
    }

    private static IConfigurationSection LoginSettings(IConfiguration configuration) => configuration.GetSection("Login");
}
