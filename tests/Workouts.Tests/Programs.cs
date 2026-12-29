using System.Net.Http.Json;

namespace Workouts.Tests;

/// <summary>What the tests of the program share.</summary>
internal static class Programs
{
    public const string Address = "/api/program";

    public static async Task<ProgramDetails> GetProgramAsync(this HttpClient http) =>
        (await http.GetFromJsonAsync<ProgramDetails>(Address, TestContext.Current.CancellationToken))!;

    /// <summary>The address of a day in the first week.</summary>
    public static async Task<string> DayAddressAsync(this HttpClient http, int weekday) =>
        $"{Address}/weeks/{(await http.GetProgramAsync()).Weeks[0].Id}/{weekday}";
}
