using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Calendar;

/// <summary>Reads from Google Calendar with the access that someone gave.</summary>
public static class GoogleApi
{
    private const int MostPages = 10; // Google can spread even a few items over several.

    /// <summary>Whether Google can't be reached or used now, and not that the person left the page.</summary>
    public static bool IsProblem(Exception failure, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested && failure is HttpRequestException or OperationCanceledException or JsonException;

    /// <summary>
    /// A token to read with, which lasts an hour. Null when the stored access no longer works, for example because the
    /// person removed it at Google.
    /// </summary>
    /// <exception cref="HttpRequestException">Google can't be reached, or has a problem.</exception>
    /// <exception cref="JsonException">Google's answer can't be read.</exception>
    public static async Task<string?> FindAccessTokenAsync(
        IServiceProvider services, string encryptedRefreshToken, CancellationToken cancellationToken)
    {
        string refreshToken;
        try
        {
            refreshToken = GoogleEndpoints.Protector(services).Unprotect(encryptedRefreshToken);
        }
        catch (CryptographicException)
        {
            return null; // The keys are lost.
        }

        var google = services.GetRequiredService<IOptionsMonitor<OAuthOptions>>().Get(GoogleEndpoints.Google);
        using var form = new FormUrlEncodedContent(
        [
            new("grant_type", "refresh_token"),
            new("refresh_token", refreshToken),
            new("client_id", google.ClientId),
            new("client_secret", google.ClientSecret),
        ]);
        using var http = services.GetRequiredService<IHttpClientFactory>().CreateClient(GoogleEndpoints.Google);
        using var response = await http.PostAsync(new Uri(google.TokenEndpoint), form, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var problem = (await response.Content.ReadFromJsonAsync<TokenAnswer>(cancellationToken))?.Error;
            return problem == "invalid_grant" ? null : throw new HttpRequestException($"Google refused to refresh: {problem}.");
        }

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenAnswer>(cancellationToken))?.AccessToken
            ?? throw new HttpRequestException("Google's answer has no token.");
    }

    /// <summary>
    /// The items on every page of a list. Null when Google can't find the list. The path is what comes after "calendar/v3/",
    /// with each part of it escaped.
    /// </summary>
    /// <exception cref="HttpRequestException">Google can't be reached, or has a problem.</exception>
    /// <exception cref="JsonException">Google's answer can't be read.</exception>
    public static async Task<List<T>?> ReadListAsync<T>(
        IServiceProvider services, string token, string path, Dictionary<string, string?> query, CancellationToken cancellationToken)
    {
        using var http = services.GetRequiredService<IHttpClientFactory>().CreateClient(GoogleEndpoints.Google);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var list = QueryHelpers.AddQueryString($"https://www.googleapis.com/calendar/v3/{path}", query);
        var items = new List<T>();
        string? page = null;
        for (var pages = 0; pages < MostPages; pages++)
        {
            var address = page is null ? list : QueryHelpers.AddQueryString(list, "pageToken", page);
            using var response = await http.GetAsync(new Uri(address), cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode(); // Also for "unauthorized": the token is new, so connecting again wouldn't help.
            var answer = await response.Content.ReadFromJsonAsync<ListAnswer<T>>(cancellationToken);
            items.AddRange(answer?.Items ?? []);
            page = answer?.NextPageToken;
            if (string.IsNullOrEmpty(page))
            {
                return items;
            }
        }

        throw new HttpRequestException($"Google's answer has more than {MostPages} pages.");
    }
}

/// <summary>What Google answers when it is asked for a token.</summary>
public sealed record TokenAnswer([property: JsonPropertyName("access_token")] string? AccessToken, string? Error);

/// <summary>What Google answers when it is asked for a list, such as of events.</summary>
public sealed record ListAnswer<T>(string? NextPageToken, IReadOnlyList<T>? Items);
