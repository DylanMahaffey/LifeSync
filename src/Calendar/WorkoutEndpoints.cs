using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Calendar;

/// <summary>Shows the page what someone planned and did in the workout app, which only answers other servers.</summary>
public static class WorkoutEndpoints
{
    private const string Service = "workouts-api";
    private const string Address = "/api/workouts";

    /// <summary>Uses the setting Workouts:Url, the address of the workout app.</summary>
    public static void AddWorkouts(this WebApplicationBuilder builder)
    {
        var url = builder.Configuration["Workouts:Url"] ?? throw new InvalidOperationException("Workouts:Url is missing.");
        builder.Services.AddServiceTokens(Service);
        builder.Services.AddHttpClient(Service, http =>
        {
            http.BaseAddress = new Uri(url);
            http.Timeout = TimeSpan.FromSeconds(10);
        });
    }

    public static void MapWorkouts(this IEndpointRouteBuilder app) =>
        app.MapGet(Address, GetAsync).RequireAuthorization();

    /// <summary>
    /// The seven days from a date on, as the workout app describes them in SessionEndpoints.cs, with the address of that app
    /// for links. "Unauthorized" means that the person has to sign in again, and "bad gateway" that an app can't be reached or used.
    /// Without a token that works, this gets one and sends the browser here again. So the browser has the new cookie before
    /// the workout app is asked, which can take longer than the person stays on the page.
    /// </summary>
    private static async Task<Results<Ok<Workouts>, RedirectHttpResult, UnauthorizedHttpResult, BadRequest<JsonElement>, StatusCodeHttpResult>> GetAsync(
        DateOnly from, DateOnly today, HttpContext context, IHttpClientFactory clients, ILogger<Program> log, CancellationToken cancellationToken)
    {
        var query = $"?from={from:O}&today={today:O}";
        try
        {
            if (await context.FindServiceTokenAsync(Service) is not { } token)
            {
                return await context.RefreshServiceTokenAsync(Service, cancellationToken)
                    ? TypedResults.LocalRedirect(Address + query)
                    : TypedResults.Unauthorized();
            }

            using var http = clients.CreateClient(Service);
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.GetAsync(new Uri($"api/sessions{query}", UriKind.Relative), cancellationToken);
            var isRefused = response.StatusCode == HttpStatusCode.BadRequest; // Says why, such as a wrong date on the device.
            if (!isRefused)
            {
                response.EnsureSuccessStatusCode();
            }

            var answer = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            return isRefused ? TypedResults.BadRequest(answer) : TypedResults.Ok(new Workouts(http.BaseAddress!.AbsoluteUri, answer));
        }
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested
            && failure is HttpRequestException or InvalidOperationException or OperationCanceledException or JsonException)
        {
            log.LogWarning(failure, "The workouts can't be read.");
            return TypedResults.StatusCode(StatusCodes.Status502BadGateway);
        }
    }
}

/// <summary>The address of the workout app, which ends in a slash, and its answer as it is.</summary>
public sealed record Workouts(string Url, JsonElement Days);
