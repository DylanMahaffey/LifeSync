using System.Net;
using System.Net.Http.Json;

namespace Workouts.Tests;

public class MissedTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private const string Address = $"{Programs.Address}/skipped";

    private static async Task<HttpStatusCode> SkipAsync(HttpClient http, DateOnly? until) =>
        (await http.PutAsJsonAsync(Address, new { until })).StatusCode;

    private static async Task<DateOnly?> SkippedUntilAsync(HttpClient http) => (await http.GetProgramAsync()).SkippedUntil;

    [Fact]
    public async Task Skipping_is_remembered_and_never_goes_back()
    {
        var http = app.SignedIn();
        Assert.Null(await SkippedUntilAsync(http));

        var yesterday = WeekTests.Today.AddDays(-1);
        Assert.Equal(HttpStatusCode.NoContent, await SkipAsync(http, yesterday.AddDays(-3)));
        Assert.Equal(yesterday.AddDays(-3), await SkippedUntilAsync(http));
        Assert.Equal(HttpStatusCode.NoContent, await SkipAsync(http, yesterday));
        Assert.Equal(HttpStatusCode.NoContent, await SkipAsync(http, yesterday.AddDays(-2))); // From a page that was left open.
        Assert.Equal(yesterday, await SkippedUntilAsync(http));
    }

    [Fact]
    public async Task Only_a_day_that_can_be_over_can_be_skipped()
    {
        var http = app.SignedIn();
        foreach (var date in new DateOnly?[] { null, DateOnly.MaxValue, WeekTests.Today.AddDays(2), WeekTests.Today.AddDays(1), new(1999, 12, 31) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, await SkipAsync(http, date));
        }

        Assert.Null(await SkippedUntilAsync(http));

        // East of the server, its today can already be yesterday.
        Assert.Equal(HttpStatusCode.NoContent, await SkipAsync(http, WeekTests.Today));
    }

    [Fact]
    public async Task People_only_skip_their_own()
    {
        var (ada, grace) = (app.SignedIn(), app.SignedIn());
        Assert.Equal(HttpStatusCode.NoContent, await SkipAsync(grace, WeekTests.Today.AddDays(-1)));
        Assert.Null(await SkippedUntilAsync(ada));
        Assert.Equal(HttpStatusCode.Unauthorized, await SkipAsync(app.CreateClient(), WeekTests.Today.AddDays(-1)));
    }
}
