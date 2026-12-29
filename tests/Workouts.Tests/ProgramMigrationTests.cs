using LoginServer.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Workouts.Data;

namespace Workouts.Tests;

/// <summary>People used to have one week, and later one program. The migrations make it the first of their programs.</summary>
public sealed class ProgramMigrationTests : IAsyncLifetime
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
    public async Task The_week_becomes_the_first_one_of_a_program_with_its_numbers_and_can_be_restored()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ada = await AddPersonAsync("ada", 1, 5);
        var grace = await AddPersonAsync("grace", 3);
        var resting = await AddPersonAsync("resting");

        await MigrateAsync();
        var programs = await _db.Programs.AsNoTracking().Include(program => program.Weeks).ThenInclude(week => week.Days)
            .Include(program => program.Weeks).ThenInclude(week => week.Movements).ToListAsync(cancellationToken);
        Assert.All(programs, program => Assert.Equal(("My program", true), (program.Name, program.IsCurrent)));
        var weeks = programs.ToDictionary(program => program.OwnerId, program => program.Weeks.Single());
        Assert.Equal(3, weeks.Count);
        Assert.Equal([1, 5], weeks[ada].Days.Select(day => day.Weekday).Order());
        Assert.Equal([(1, 1, 8), (5, 5, 8)], weeks[ada].Movements.OrderBy(movement => movement.Weekday)
            .Select(movement => (movement.Weekday, movement.Sets!.Value, movement.Targets.Single().Reps!.Value)));
        Assert.Equal(3, Assert.Single(weeks[grace].Days).Weekday);
        Assert.Empty(weeks[resting].Days);
        Assert.All(await _db.People.AsNoTracking().ToListAsync(cancellationToken), person => Assert.True(person.UsesKilograms));

        // A second week and a second program are lost on the way back.
        var template = weeks[ada].Days[0].DayTemplateId;
        _db.Add(new ProgramWeek { ProgramId = weeks[ada].ProgramId, Days = [new() { Weekday = 7, DayTemplateId = template }] });
        _db.Add(new SavedProgram { OwnerId = ada, Name = "Cut", Weeks = [new() { Days = [new() { Weekday = 6, DayTemplateId = template }] }] });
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
