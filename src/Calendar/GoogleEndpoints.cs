using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Calendar.Data;
using LifeSync;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Calendar;

/// <summary>
/// Connects someone's Google calendar, and disconnects it. The calendar only gets the right to read events. What Google
/// gives for that is stored encrypted, and never reaches the page.
/// </summary>
public static class GoogleEndpoints
{
    /// <summary>The name of the connection in ASP.NET Core, and of the client that talks to Google.</summary>
    public const string Google = "Google";

    private const string Page = "/google";
    private const string ReadEvents = "https://www.googleapis.com/auth/calendar.events.readonly";
    private const string Person = "person";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10); // A page waits for it.

    /// <summary>Uses the settings Google:ClientId and Google:ClientSecret. Without them, nobody can connect.</summary>
    public static void AddGoogle(this WebApplicationBuilder builder)
    {
        var (id, secret) = (builder.Configuration["Google:ClientId"], builder.Configuration["Google:ClientSecret"]);
        if (string.IsNullOrEmpty(id) != string.IsNullOrEmpty(secret))
        {
            throw new InvalidOperationException("Google:ClientId and Google:ClientSecret need each other. One is missing.");
        }

        // The workouts put new tokens in the cookie at the same time. Renewing it here would put the old ones back.
        // Also without settings, because the week asks for the events all the same.
        builder.Services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
            options.Events.OnCheckSlidingExpiration = context =>
            {
                context.ShouldRenew &= !context.Request.Path.StartsWithSegments(GoogleEvents.Path);
                return Task.CompletedTask;
            });

        builder.Services.AddHttpClient(Google, http => http.Timeout = Timeout);
        if (string.IsNullOrEmpty(id))
        {
            return;
        }

        builder.Services.AddAuthentication().AddOAuth(Google, options =>
        {
            options.ClientId = id;
            options.ClientSecret = secret!;
            options.AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
            options.TokenEndpoint = "https://oauth2.googleapis.com/token";
            options.CallbackPath = $"{Page}/callback";
            options.Scope.Add(ReadEvents);
            options.UsePkce = true;
            options.BackchannelTimeout = Timeout;

            // Google only gives a refresh token for "offline", and for a second connection only when it asks again.
            options.AdditionalAuthorizationParameters["access_type"] = "offline";
            options.AdditionalAuthorizationParameters["prompt"] = "consent";

            options.Events.OnCreatingTicket = SaveAsync;
            options.Events.OnTicketReceived = context =>
            {
                // Without this, connecting Google would also replace who is signed in.
                context.Response.Redirect(Page);
                context.HandleResponse();
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = context =>
            {
                // For example, the person didn't allow it. The failure is already in the log.
                context.Response.Redirect($"{Page}?failed");
                context.HandleResponse();
                return Task.CompletedTask;
            };
        });
    }

    public static void MapGoogle(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/google", FindStateAsync).RequireAuthorization();

        // The SameSite=Lax cookie isn't sent with posts from other sites, so they can't trigger this.
        app.MapPost($"{Page}/connect", ConnectAsync);

        app.MapDelete("/api/google", DisconnectAsync).RequireAuthorization();
    }

    private static async Task<IResult> ConnectAsync(
        ClaimsPrincipal user, CalendarDbContext db, IServiceProvider services, IAuthenticationSchemeProvider schemes,
        CancellationToken cancellationToken)
    {
        if (user.Identity?.IsAuthenticated != true || await schemes.GetSchemeAsync(Google) is null)
        {
            return Results.Redirect(Page);
        }

        try
        {
            if (!await ForgetExpiredAsync(user.GetId(), db, services, cancellationToken))
            {
                return Results.Redirect(Page);
            }
        }
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested
            && failure is HttpRequestException or OperationCanceledException or JsonException)
        {
            Log(services).LogWarning(failure, "Google can't say whether the access still works.");
            return Results.Redirect($"{Page}?unreachable");
        }

        var properties = new AuthenticationProperties { RedirectUri = Page };
        properties.Items[Person] = user.GetId().ToString();
        return Results.Challenge(properties, [Google]);
    }

    /// <summary>
    /// Deletes a connection that no longer works, so that the person can connect again. False when they have one that works:
    /// a second one would replace it, and it could then no longer be withdrawn at Google.
    /// </summary>
    /// <exception cref="HttpRequestException">Google can't be reached, or has a problem.</exception>
    /// <exception cref="JsonException">Google's answer can't be read.</exception>
    private static async Task<bool> ForgetExpiredAsync(
        Guid personId, CalendarDbContext db, IServiceProvider services, CancellationToken cancellationToken)
    {
        var encrypted = await db.FindGoogleTokenAsync(personId, cancellationToken);
        if (encrypted is null)
        {
            return true;
        }

        if (await GoogleEvents.FindAccessTokenAsync(services, encrypted, cancellationToken) is not null)
        {
            return false;
        }

        await db.GoogleConnections
            .Where(connection => connection.PersonId == personId && connection.EncryptedRefreshToken == encrypted)
            .ExecuteDeleteAsync(cancellationToken);
        return true;
    }

    private static async Task<GoogleState> FindStateAsync(
        ClaimsPrincipal user, CalendarDbContext db, IAuthenticationSchemeProvider schemes, CancellationToken cancellationToken)
    {
        var personId = user.GetId();
        return new GoogleState(
            await schemes.GetSchemeAsync(Google) is not null,
            await db.GoogleConnections.AnyAsync(connection => connection.PersonId == personId, cancellationToken));
    }

    /// <summary>Stores what Google gave, for the person who began to connect. What can't be stored is withdrawn.</summary>
    /// <exception cref="AuthenticationFailureException">Someone else is signed in by now, or Google gave too little.</exception>
    private static async Task SaveAsync(OAuthCreatingTicketContext context)
    {
        try
        {
            var http = context.HttpContext;
            var session = await http.AuthenticateAsync();
            if (session.Principal?.GetId() is not { } personId || context.Properties.Items[Person] != personId.ToString())
            {
                throw new AuthenticationFailureException("The person who began to connect Google is no longer signed in.");
            }

            var given = context.TokenResponse.Response!.RootElement.TryGetProperty("scope", out var scope) ? scope.GetString() : null;
            if (given?.Split(' ').Contains(ReadEvents) != true || string.IsNullOrEmpty(context.RefreshToken))
            {
                throw new AuthenticationFailureException("Google gave no lasting right to read events.");
            }

            // Goes on when the person leaves the page, or it could be stored and then withdrawn.
            await http.RequestServices.GetRequiredService<CalendarDbContext>().SaveGoogleConnectionAsync(
                personId, Protector(http.RequestServices).Protect(context.RefreshToken), CancellationToken.None);
        }
        catch
        {
            await WithdrawAsync(context.HttpContext.RequestServices, context.AccessToken!);
            throw;
        }
    }

    /// <summary>
    /// Deletes the connection, and then asks Google to withdraw the access. When Google can't do that now, the connection is
    /// gone all the same, and the page says how to remove the access at Google. Goes on when the person leaves the page,
    /// because nothing else knows the token after this.
    /// </summary>
    private static async Task<Disconnected> DisconnectAsync(ClaimsPrincipal user, CalendarDbContext db, IServiceProvider services)
    {
        var personId = user.GetId();
        var encrypted = await db.FindGoogleTokenAsync(personId, CancellationToken.None);

        // None are deleted when another tab did it, or connected again at the same moment. What Google said there isn't known.
        var deleted = await db.GoogleConnections
            .Where(connection => connection.PersonId == personId && connection.EncryptedRefreshToken == encrypted)
            .ExecuteDeleteAsync(CancellationToken.None);
        if (deleted == 0)
        {
            return new Disconnected(IsWithdrawn: false);
        }

        try
        {
            return new Disconnected(await WithdrawAsync(services, Protector(services).Unprotect(encrypted!)));
        }
        catch (CryptographicException failure)
        {
            Log(services).LogWarning(failure, "The stored access to Google can't be read, so Google can't withdraw it.");
            return new Disconnected(IsWithdrawn: false);
        }
    }

    /// <summary>Whether Google confirms that a token, and the access that belongs to it, no longer works.</summary>
    private static async Task<bool> WithdrawAsync(IServiceProvider services, string token)
    {
        try
        {
            using var http = services.GetRequiredService<IHttpClientFactory>().CreateClient(Google);
            using var form = new FormUrlEncodedContent([new("token", token)]);
            using var response = await http.PostAsync(new Uri("https://oauth2.googleapis.com/revoke"), form);
            if (response.IsSuccessStatusCode
                || (await response.Content.ReadAsStringAsync()).Contains("invalid_token", StringComparison.Ordinal)) // Already gone.
            {
                return true;
            }

            Log(services).LogWarning("Google didn't withdraw the access. It answered {Status}.", (int)response.StatusCode);
        }
        catch (Exception failure) when (failure is HttpRequestException or OperationCanceledException)
        {
            Log(services).LogWarning(failure, "Google can't be reached to withdraw the access.");
        }

        return false;
    }

    private static ILogger Log(IServiceProvider services) => services.GetRequiredService<ILogger<Program>>();

    public static IDataProtector Protector(IServiceProvider services) =>
        services.GetDataProtector("Calendar.GoogleRefreshToken");
}

/// <summary>Whether this server can connect to Google, and whether the person did.</summary>
public sealed record GoogleState(bool IsAvailable, bool IsConnected);

/// <summary>Whether Google confirmed that the calendar has no access any more.</summary>
public sealed record Disconnected(bool IsWithdrawn);
