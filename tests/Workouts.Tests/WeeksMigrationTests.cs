using LoginServer.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Workouts.Data;

namespace Workouts.Tests;

/// <summary>A program used to be one week. The migration makes it the first of its weeks.</summary>
public sealed class WeeksMigrationTests : IAsyncLifetime
{
    private const string Before = "AddWorkouts";

    private readonly WorkoutsDbContext _db = new(
        new DbContextOptionsBuilder<WorkoutsDbContext>().UseNpgsql(TestDatabase.NewConnectionString()).Options);

    public async ValueTask InitializeAsync() => await MigrateAsync(Before);

    public ValueTask DisposeAsync() => _db.DisposeAsync();

    private Task MigrateAsync(string? migration = null) =>
        _db.GetService<IMigrator>().MigrateAsync(migration, TestContext.Current.CancellationToken);

    /// <summary>Someone with a day template on these days, and three sets of eight on each.</summary>
    private async Task<Guid> AddPersonAsync(string username, params int[] weekdays)
    {
        var (person, movement, day) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        const string targets = """[{"Reps": 8, "InKilograms": false}]""";
        await _db.Database.ExecuteSqlAsync($"""
            INSERT INTO "People" ("Id", "Username", "UsesKilograms") VALUES ({person}, {username}, true);
            INSERT INTO "Movements" ("Id", "OwnerId", "Name", "Key") VALUES ({movement}, {person}, 'Dips', 'dips');
            INSERT INTO "Days" ("Id", "OwnerId", "Title", "MovementIds", "UpdatedAtUtc")
            VALUES ({day}, {person}, {username}, ARRAY[{movement}], now());
            INSERT INTO "ProgramDays" ("Id", "OwnerId", "Weekday", "DayTemplateId")
            SELECT uuidv7(), {person}, weekday, {day} FROM unnest({weekdays}) AS weekday;
            INSERT INTO "PlannedMovements" ("Id", "OwnerId", "Weekday", "DayTemplateId", "MovementId", "Repeat", "Sets", "Targets")
            SELECT uuidv7(), {person}, weekday, {day}, {movement}, 0, weekday, {targets}::jsonb
            FROM unnest({weekdays}) AS weekday
            """, TestContext.Current.CancellationToken);
        return person;
    }

    [Fact]
    public async Task The_week_becomes_the_first_one_with_its_numbers_and_can_be_restored()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ada = await AddPersonAsync("ada", 1, 5);
        var grace = await AddPersonAsync("grace", 3);
        var resting = await AddPersonAsync("resting");

        await MigrateAsync();
        var weeks = await _db.ProgramWeeks.AsNoTracking().Include(week => week.Days).Include(week => week.Movements)
            .ToDictionaryAsync(week => week.OwnerId, cancellationToken);
        Assert.Equal(3, weeks.Count);
        Assert.Equal([1, 5], weeks[ada].Days.Select(day => day.Weekday).Order());
        Assert.Equal([(1, 1, 8), (5, 5, 8)], weeks[ada].Movements.OrderBy(movement => movement.Weekday)
            .Select(movement => (movement.Weekday, movement.Sets!.Value, movement.Targets.Single().Reps!.Value)));
        Assert.Equal(3, Assert.Single(weeks[grace].Days).Weekday);
        Assert.Empty(weeks[resting].Days);
        Assert.All(await _db.People.AsNoTracking().ToListAsync(cancellationToken), person => Assert.True(person.UsesKilograms));

        // A second week is lost on the way back.
        var template = weeks[ada].Days[0].DayTemplateId;
        _db.Add(new ProgramWeek { OwnerId = ada, Days = [new() { Weekday = 7, DayTemplateId = template }] });
        await _db.SaveChangesAsync(cancellationToken);
        await MigrateAsync(Before);
        Assert.Equal("1,5", await _db.Database.SqlQuery<string>(
            $"""SELECT string_agg("Weekday"::text, ',' ORDER BY "Weekday") AS "Value" FROM "ProgramDays" WHERE "OwnerId" = {ada}""")
            .SingleAsync(cancellationToken));
        Assert.Equal("1,5", await _db.Database.SqlQuery<string>(
            $"""SELECT string_agg("Weekday"::text, ',' ORDER BY "Weekday") AS "Value" FROM "PlannedMovements" WHERE "OwnerId" = {ada}""")
            .SingleAsync(cancellationToken));
    }
}
