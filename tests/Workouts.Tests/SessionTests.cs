using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Workouts.Data;

namespace Workouts.Tests;

public class SessionTests(WorkoutsFactory app) : IClassFixture<WorkoutsFactory>
{
    private static DateOnly Today => WeekTests.Today;

    private static string AddressOf(DateOnly from, DateOnly? today = null) => $"/api/sessions?from={from:yyyy-MM-dd}&today={today ?? Today:yyyy-MM-dd}";

    /// <summary>A new person: signed in to the workout app, and as another app that asks about them.</summary>
    private async Task<(HttpClient Person, HttpClient Calendar)> SignInAsync()
    {
        var (id, username) = (Guid.CreateVersion7(), $"ada-{Guid.NewGuid():N}"[..30]);
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>()
            .SavePersonAsync(id, username, TestContext.Current.CancellationToken);
        return (app.SignedInAs(new("sub", id.ToString()), new("preferred_username", username)), With(app.CreateToken(id)));
    }

    private HttpClient With(string token)
    {
        var http = app.SignedOut();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    private static async Task<List<SessionDay>> ListAsync(HttpClient calendar, DateOnly from, DateOnly? today = null) =>
        (await calendar.GetFromJsonAsync<List<SessionDay>>(AddressOf(from, today), TestContext.Current.CancellationToken))!;

    /// <summary>Such as "Planned Push", for each date in the week that has anything.</summary>
    private static async Task<(DateOnly, string)[]> DescribeAsync(HttpClient calendar, DateOnly from) =>
        [.. (await ListAsync(calendar, from)).SelectMany(day => day.Sessions, (day, session) => (day.Date, $"{session.Status} {session.Title}"))];

    private static async Task<Guid> LogAsync(HttpClient http, DateOnly date, string title, bool isFinished = true)
    {
        var id = Guid.CreateVersion7();
        var workout = new WorkoutInput(date, title, isFinished,
            [new("Dips", new(null, []), [new(8, null, null, null, false)])]);
        (await http.PostAsJsonAsync("/api/workouts", new NewWorkout(id, workout))).EnsureSuccessStatusCode();
        return id;
    }

    [Fact]
    public async Task The_week_has_what_is_planned_and_rest_days_without_sessions()
    {
        var (person, calendar) = await SignInAsync();
        var (push, run) = (await ChangedDateTests.AddDayAsync(person), await ChangedDateTests.AddDayAsync(person, "Run"));
        await ChangedDateTests.PlanAsync(person, Today.AddDays(1), push);
        await ChangedDateTests.PlanAsync(person, Today.AddDays(2), push);
        await ChangedDateTests.PlanAsync(person, Today.AddDays(3), push);
        (await ChangedDateTests.ChangeAsync(person, Today.AddDays(2), run)).EnsureSuccessStatusCode();
        (await ChangedDateTests.ChangeAsync(person, Today.AddDays(3), null)).EnsureSuccessStatusCode();
        (await ChangedDateTests.ChangeAsync(person, Today.AddDays(4), run)).EnsureSuccessStatusCode();

        Assert.Equal(Enumerable.Range(0, 7).Select(Today.AddDays), (await ListAsync(calendar, Today)).Select(day => day.Date));
        Assert.Equal(
            [(Today.AddDays(1), "Planned Push"), (Today.AddDays(2), "Planned Run"), (Today.AddDays(4), "Planned Run")],
            await DescribeAsync(calendar, Today));

        // Changes are for one date, and the program goes on.
        Assert.Equal(
            [(Today.AddDays(8), "Planned Push"), (Today.AddDays(9), "Planned Push"), (Today.AddDays(10), "Planned Push")],
            await DescribeAsync(calendar, Today.AddDays(7)));
    }

    [Fact]
    public async Task The_weeks_of_a_program_take_turns()
    {
        var (person, calendar) = await SignInAsync();
        var push = await ChangedDateTests.AddDayAsync(person);
        (await person.AddWeekAsync((await person.GetProgramAsync()).Id)).EnsureSuccessStatusCode();
        await ChangedDateTests.PlanAsync(person, Today, push); // Only in the week that today is in.
        await LogAsync(person, Today.AddDays(-15), "Run"); // The program counts from here on.

        Assert.Equal([(Today, "Planned Push")], await DescribeAsync(calendar, Today));
        Assert.Empty(await DescribeAsync(calendar, Today.AddDays(7)));
        Assert.Equal([(Today.AddDays(14), "Planned Push")], await DescribeAsync(calendar, Today.AddDays(14)));
        Assert.Empty(await DescribeAsync(calendar, Today.AddDays(-7)));
        Assert.Equal([(Today.AddDays(-14), "Planned Push")], await DescribeAsync(calendar, Today.AddDays(-14)));
    }

    [Fact]
    public async Task What_was_logged_replaces_what_was_planned()
    {
        var (person, calendar) = await SignInAsync();
        var push = await ChangedDateTests.AddDayAsync(person);
        await ChangedDateTests.PlanAsync(person, Today, push);
        var yesterday = Today.AddDays(-1);
        var (run, swim) = (await LogAsync(person, yesterday, "Run"), await LogAsync(person, yesterday, "Swim"));
        var open = await LogAsync(person, Today, "Pull", isFinished: false);

        var week = await ListAsync(calendar, yesterday);
        Assert.Equal([new("Run", SessionStatus.Done, run), new("Swim", SessionStatus.Done, swim)], week[0].Sessions);
        Assert.Equal([new("Pull", SessionStatus.Open, open)], week[1].Sessions);
    }

    [Fact]
    public async Task Days_before_someone_switched_programs_only_have_what_was_logged()
    {
        var (person, calendar) = await SignInAsync();
        await ChangedDateTests.SwitchToNewAsync(person);
        var push = await ChangedDateTests.AddDayAsync(person);
        var from = Today.AddDays(-6);
        for (var days = 0; days < 7; days++)
        {
            await ChangedDateTests.PlanAsync(person, Today.AddDays(days), push); // Every day of the week.
        }

        await LogAsync(person, from, "Run");
        Assert.Equal([(from, "Done Run"), (Today, "Planned Push")], await DescribeAsync(calendar, from));
        Assert.Equal([.. Enumerable.Repeat(true, 6), false], (await ListAsync(calendar, from)).Select(day => day.IsBeforeProgram));
    }

    [Fact]
    public async Task Today_still_has_its_plan_for_someone_who_switched_programs_and_then_flew_west()
    {
        var (person, calendar) = await SignInAsync();
        await ChangedDateTests.SwitchToNewAsync(person);
        var yesterday = Today.AddDays(-1);
        await ChangedDateTests.PlanAsync(person, yesterday.AddDays(7), await ChangedDateTests.AddDayAsync(person));

        var day = (await ListAsync(calendar, yesterday, today: yesterday))[0];
        Assert.False(day.IsBeforeProgram);
        Assert.Equal([new("Push", SessionStatus.Planned, null)], day.Sessions);
    }

    [Fact]
    public async Task A_program_that_was_never_switched_counts_from_the_first_workout_on()
    {
        var (person, calendar) = await SignInAsync();
        var push = await ChangedDateTests.AddDayAsync(person);
        for (var days = 0; days < 7; days++)
        {
            await ChangedDateTests.PlanAsync(person, Today.AddDays(days), push);
        }

        var from = Today.AddDays(-3);
        Assert.Equal([true, true, true, false, false, false, false], (await ListAsync(calendar, from)).Select(day => day.IsBeforeProgram));
        Assert.Equal((Today, "Planned Push"), (await DescribeAsync(calendar, from))[0]);

        await LogAsync(person, Today.AddDays(-2), "Run");
        Assert.Equal(
            [(Today.AddDays(-2), "Done Run"), (Today.AddDays(-1), "Planned Push"), (Today, "Planned Push")],
            (await DescribeAsync(calendar, from))[..3]);
    }

    [Fact]
    public async Task People_only_get_their_own_sessions()
    {
        var (ada, _) = await SignInAsync();
        var (_, graceCalendar) = await SignInAsync();
        await ChangedDateTests.PlanAsync(ada, Today, await ChangedDateTests.AddDayAsync(ada));
        await LogAsync(ada, Today.AddDays(-1), "Run");
        Assert.Empty(await DescribeAsync(graceCalendar, Today.AddDays(-1)));

        Assert.Empty(await ListAsync(With(app.CreateToken(Guid.CreateVersion7())), Today)); // Never signed in to this app.
    }

    [Fact]
    public async Task Dates_that_make_no_sense_are_refused()
    {
        var (_, calendar) = await SignInAsync();
        async Task<HttpStatusCode> AskAsync(string address) =>
            (await calendar.GetAsync(address, TestContext.Current.CancellationToken)).StatusCode;

        foreach (var from in new DateOnly[] { DateOnly.MinValue, new(1999, 12, 31), Today.AddDays(368), DateOnly.MaxValue })
        {
            Assert.Equal(HttpStatusCode.BadRequest, await AskAsync(AddressOf(from)));
        }

        Assert.Equal(HttpStatusCode.BadRequest, await AskAsync(AddressOf(Today, Today.AddDays(-4))));
        Assert.Equal(HttpStatusCode.BadRequest, await AskAsync("/api/sessions"));
        Assert.Equal(HttpStatusCode.OK, await AskAsync(AddressOf(new(2000, 1, 1))));
        Assert.Equal(HttpStatusCode.OK, await AskAsync(AddressOf(Today.AddDays(365))));
    }

    public static TheoryData<string, HttpStatusCode> WrongTokens => new()
    {
        { "signature", HttpStatusCode.Unauthorized },
        { "no signature", HttpStatusCode.Unauthorized },
        { "issuer", HttpStatusCode.Unauthorized },
        { "expired", HttpStatusCode.Unauthorized },
        { "recipient", HttpStatusCode.Unauthorized },
        { "type", HttpStatusCode.Unauthorized },
        { "scope", HttpStatusCode.Forbidden },
        { "similar scope", HttpStatusCode.Forbidden },
        { "no scope", HttpStatusCode.Forbidden },
    };

    [Theory]
    [MemberData(nameof(WrongTokens))]
    public async Task A_token_with_one_thing_wrong_is_refused(string wrong, HttpStatusCode expected)
    {
        using var otherKey = RSA.Create(2048);
        var token = app.CreateToken(Guid.CreateVersion7(), token =>
        {
            switch (wrong)
            {
                case "signature":
                    token.SigningCredentials = new(new RsaSecurityKey(otherKey), SecurityAlgorithms.RsaSha256);
                    break;
                case "no signature":
                    token.SigningCredentials = null;
                    break;
                case "issuer":
                    token.Issuer = "https://other.test/";
                    break;
                case "expired":
                    token.IssuedAt = DateTime.UtcNow.AddMinutes(-17);
                    token.Expires = DateTime.UtcNow.AddMinutes(-2);
                    break;
                case "recipient":
                    token.Audience = "recipes-api";
                    break;
                case "type":
                    token.TokenType = "JWT";
                    break;
                case "scope":
                    token.Claims["scope"] = "openid";
                    break;
                case "similar scope":
                    token.Claims["scope"] = "workouts-api-2";
                    break;
                case "no scope":
                    token.Claims.Remove("scope");
                    break;
            }
        });
        var response = await With(token).GetAsync(AddressOf(Today), TestContext.Current.CancellationToken);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task The_cookie_and_the_token_each_only_work_at_their_own_addresses()
    {
        var (person, calendar) = await SignInAsync();
        async Task<HttpStatusCode> AskAsync(HttpClient http, string address) =>
            (await http.GetAsync(address, TestContext.Current.CancellationToken)).StatusCode;

        Assert.Equal(HttpStatusCode.OK, await AskAsync(calendar, AddressOf(Today)));
        Assert.Equal(HttpStatusCode.Unauthorized, await AskAsync(person, AddressOf(Today)));
        Assert.Equal(HttpStatusCode.Unauthorized, await AskAsync(app.SignedOut(), AddressOf(Today)));

        Assert.Equal(HttpStatusCode.OK, await AskAsync(person, Programs.Address));
        Assert.Equal(await AskAsync(app.SignedOut(), Programs.Address), await AskAsync(calendar, Programs.Address));
        Assert.NotEqual(HttpStatusCode.OK, await AskAsync(calendar, Programs.Address));
    }
}
