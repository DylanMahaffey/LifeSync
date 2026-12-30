using System.Net.Http.Json;

namespace Workouts.Tests;

/// <summary>What the tests of the program share.</summary>
internal static class Programs
{
    public const string Address = "/api/program";

    public static async Task<ProgramDetails> GetProgramAsync(this HttpClient http) =>
        (await http.GetFromJsonAsync<ProgramDetails>(Address, TestContext.Current.CancellationToken))!;

    /// <summary>Adds a week after this one, or else after the last week that the program has now.</summary>
    public static async Task<HttpResponseMessage> AddWeekAsync(
        this HttpClient http, Guid programId, Guid? lastWeekId = null, DateOnly? today = null)
    {
        if (lastWeekId is null)
        {
            var programs = await http.GetFromJsonAsync<List<ProgramSummary>>(SavedProgramTests.Address, TestContext.Current.CancellationToken);
            var firstWeekId = programs!.Single(program => program.Id == programId).FirstWeekId;
            var program = await http.GetFromJsonAsync<ProgramDetails>($"{Address}/weeks/{firstWeekId}", TestContext.Current.CancellationToken);
            lastWeekId = program!.Weeks[^1].Id;
        }

        return await http.PostAsJsonAsync(
            $"{Address}/weeks", new { programId, lastWeekId, today = today ?? WeekTests.Today }, TestContext.Current.CancellationToken);
    }

    /// <summary>The address of a day in the first week.</summary>
    public static async Task<string> DayAddressAsync(this HttpClient http, int weekday) =>
        $"{Address}/weeks/{(await http.GetProgramAsync()).Weeks[0].Id}/{weekday}";
}
