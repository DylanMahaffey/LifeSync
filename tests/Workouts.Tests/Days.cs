using System.Net.Http.Json;

namespace Workouts.Tests;

/// <summary>What the tests that need a day template share.</summary>
internal static class Days
{
    public const string Address = "/api/days";

    public static Task<HttpResponseMessage> SendDayAsync(this HttpClient http, object day, Guid? id = null) =>
        http.PostAsJsonAsync(Address, new { id = id ?? Guid.CreateVersion7(), day }, TestContext.Current.CancellationToken);
}
