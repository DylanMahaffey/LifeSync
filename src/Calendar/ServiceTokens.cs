using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Calendar;

/// <summary>
/// Gets access tokens from the login server, to ask another app about whoever is signed in. They are kept in the encrypted
/// sign-in cookie, so they never reach the page.
/// </summary>
public static class ServiceTokens
{
    private const string RefreshToken = "refresh_token";
    private const int MostTries = 3;
    private const int ShortestLifetime = 120; // In seconds. The last minute isn't used, and one more is a margin.

    /// <summary>
    /// Asks for the right to call a service when someone signs in. The login server allows it for the apps that have the
    /// service in LoginServer:Clients.
    /// </summary>
    public static void AddServiceTokens(this IServiceCollection services, string service)
    {
        // ASP.NET Core would let any request renew an old cookie, and so put back tokens that another request just replaced.
        // RefreshServiceTokenAsync renews it instead.
        services.Configure<CookieAuthenticationOptions>(
            CookieAuthenticationDefaults.AuthenticationScheme, options => options.SlidingExpiration = false);
        services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
        {
            options.Scope.Add("offline_access");
            options.Scope.Add(service);
            options.BackchannelTimeout = TimeSpan.FromSeconds(10); // A page waits for it. One minute without this.
        });
    }

    /// <summary>The token that works for one service. Null when there is none yet, or when it expires within a minute.</summary>
    public static async Task<string?> FindServiceTokenAsync(this HttpContext context, string service)
    {
        var properties = (await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme)).Properties!;
        return properties.GetTokenValue(service) is { } token
            && DateTimeOffset.Parse(properties.GetTokenValue(ExpiryOf(service))!, CultureInfo.InvariantCulture) > DateTimeOffset.UtcNow.AddMinutes(1)
            ? token
            : null;
    }

    /// <summary>
    /// Puts a new token for a service in the cookie, and renews the cookie. Each refresh token works once, so send the answer
    /// right after this: if the person leaves before it arrives, the browser keeps the old cookie, and they soon have to sign
    /// in again. False when they have to do that now, for example because they changed their password.
    /// </summary>
    /// <exception cref="HttpRequestException">
    /// The login server can't be reached, has a problem, or gives tokens that last less than two minutes.
    /// </exception>
    /// <exception cref="InvalidOperationException">The login server's settings can't be read.</exception>
    public static async Task<bool> RefreshServiceTokenAsync(this HttpContext context, string service, CancellationToken cancellationToken)
    {
        var session = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var properties = session.Properties!;

        // Someone who signed in before the calendar could ask other apps has none.
        if (properties.GetTokenValue(RefreshToken) is not { } refreshToken)
        {
            return false;
        }

        var login = context.RequestServices.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);
        var addresses = await login.ConfigurationManager!.GetConfigurationAsync(cancellationToken);
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = RefreshToken,
            [RefreshToken] = refreshToken,
            ["scope"] = service,
            ["client_id"] = login.ClientId!,
            ["client_secret"] = login.ClientSecret!,
        };

        // When tabs refresh at the same moment, the login server accepts one of them. For a short time after that, it also
        // accepts the used refresh token, so the others try again, each after a different wait.
        var answer = await RefreshAsync(login.Backchannel, addresses.TokenEndpoint, form, cancellationToken);
        for (var tries = 1; answer is null && tries < MostTries; tries++)
        {
            await Task.Delay(Random.Shared.Next(50, 250), cancellationToken);
            answer = await RefreshAsync(login.Backchannel, addresses.TokenEndpoint, form, cancellationToken);
        }

        if (answer is null)
        {
            return false;
        }

        if (string.IsNullOrEmpty(answer.AccessToken) || string.IsNullOrEmpty(answer.RefreshToken)
            || !int.TryParse(answer.ExpiresIn, CultureInfo.InvariantCulture, out var seconds))
        {
            throw new HttpRequestException("The login server's answer has no tokens, or doesn't say when they expire.");
        }

        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(seconds);
        string[] replaced = [RefreshToken, service, ExpiryOf(service)];
        properties.StoreTokens([
            .. properties.GetTokens().Where(token => !replaced.Contains(token.Name)),
            new() { Name = RefreshToken, Value = answer.RefreshToken },
            new() { Name = service, Value = answer.AccessToken },
            new() { Name = ExpiryOf(service), Value = expiresAt.ToString("O", CultureInfo.InvariantCulture) },
        ]);
        (properties.IssuedUtc, properties.ExpiresUtc) = (null, null); // The cookie lasts as long as a new one again.
        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, session.Principal!, properties);

        // FindServiceTokenAsync doesn't find a token with a minute or less left, so the page would be sent here again and
        // again. The cookie above is still sent, because the old refresh token is used up.
        return seconds >= ShortestLifetime
            ? true
            : throw new HttpRequestException($"The login server's tokens last {seconds} seconds. They need {ShortestLifetime}.");
    }

    private static string ExpiryOf(string service) => $"{service}_expires_at";

    /// <summary>Null when the login server doesn't accept the refresh token.</summary>
    private static async Task<OpenIdConnectMessage?> RefreshAsync(
        HttpClient http, string address, Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(form);
        using var response = await http.PostAsync(new Uri(address), content, cancellationToken);
        var isRefused = response.StatusCode == HttpStatusCode.BadRequest;
        if (!isRefused)
        {
            response.EnsureSuccessStatusCode();
        }

        var answer = ReadAnswer(await response.Content.ReadAsStringAsync(cancellationToken));
        return !isRefused ? answer
            : answer.Error == "invalid_grant" ? null
            : throw new HttpRequestException($"The login server refused to refresh: {answer.Error}.");
    }

    private static OpenIdConnectMessage ReadAnswer(string json)
    {
        try
        {
            return new OpenIdConnectMessage(json);
        }
        catch (ArgumentException failure)
        {
            throw new HttpRequestException("The login server's answer can't be read.", failure);
        }
    }
}
