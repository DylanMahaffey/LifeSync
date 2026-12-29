using Microsoft.EntityFrameworkCore;

namespace Workouts.Data;

public class WorkoutsDbContext(DbContextOptions<WorkoutsDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<DayTemplate> Days => Set<DayTemplate>();
    public DbSet<ProgramWeek> ProgramWeeks => Set<ProgramWeek>();
    public DbSet<ProgramDay> ProgramDays => Set<ProgramDay>();
    public DbSet<PlannedMovement> PlannedMovements => Set<PlannedMovement>();
    public DbSet<Workout> Workouts => Set<Workout>();
    public DbSet<LoggedMovement> LoggedMovements => Set<LoggedMovement>();

    /// <summary>
    /// Remembers the username that the login server gave, each time someone signs in, and gives new people the first week
    /// of their program. Both happen in one transaction. The first part locks the person, so that they never get two.
    /// </summary>
    public Task SavePersonAsync(Guid id, string username, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""
            INSERT INTO "People" ("Id", "Username") VALUES ({id}, {username})
            ON CONFLICT ("Id") DO UPDATE SET "Username" = EXCLUDED."Username";
            INSERT INTO "ProgramWeeks" ("Id", "OwnerId") SELECT {Guid.CreateVersion7()}, {id}
            WHERE NOT EXISTS (SELECT 1 FROM "ProgramWeeks" WHERE "OwnerId" = {id})
            """, cancellationToken);

    /// <summary>
    /// Adds the movements that the person hasn't used before, and returns the ID of each one in the same order. A name that
    /// they now spell with other capitals is changed everywhere.
    /// </summary>
    public async Task<List<Guid>> SaveMovementsAsync(
        Guid ownerId, IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        // Always in the same order, so that two saves at the same time can't wait for each other.
        var movements = names.Select(name => name.Trim()).DistinctBy(MakeKey).OrderBy(MakeKey, StringComparer.Ordinal).ToList();
        Guid[] newIds = [.. movements.Select(_ => Guid.CreateVersion7())];
        string[] newNames = [.. movements];
        string[] keys = [.. movements.Select(MakeKey)];
        await Database.ExecuteSqlAsync($"""
            INSERT INTO "Movements" ("Id", "OwnerId", "Name", "Key")
            SELECT id, {ownerId}, name, key FROM unnest({newIds}, {newNames}, {keys}) AS used(id, name, key)
            ON CONFLICT ("OwnerId", "Key") DO UPDATE SET "Name" = EXCLUDED."Name"
            """, cancellationToken);

        var ids = await Movements.Where(movement => movement.OwnerId == ownerId && keys.Contains(movement.Key))
            .ToDictionaryAsync(movement => movement.Key, movement => movement.Id, cancellationToken);
        return [.. names.Select(name => ids[MakeKey(name.Trim())])];
    }

    /// <summary>
    /// Puts one of the person's own day templates on a day of one of their weeks, in place of what was there. False when
    /// they have no such template or week. Locks both while saving, so that they can't be deleted halfway.
    /// </summary>
    public async Task<bool> SaveProgramDayAsync(
        Guid ownerId, Guid weekId, int weekday, Guid dayId, CancellationToken cancellationToken) =>
        await Database.ExecuteSqlAsync($"""
            INSERT INTO "ProgramDays" ("Id", "WeekId", "Weekday", "DayTemplateId")
            SELECT {Guid.CreateVersion7()}, week."Id", {weekday}, day."Id"
            FROM "ProgramWeeks" AS week JOIN "Days" AS day ON day."OwnerId" = week."OwnerId"
            WHERE week."Id" = {weekId} AND day."Id" = {dayId} AND week."OwnerId" = {ownerId} FOR KEY SHARE
            ON CONFLICT ("WeekId", "Weekday") DO UPDATE SET "DayTemplateId" = EXCLUDED."DayTemplateId"
            """, cancellationToken) == 1;

    private static string MakeKey(string name) => name.Normalize().ToLowerInvariant();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Person>(person =>
        {
            person.Property(p => p.Id).ValueGeneratedNever();
            person.Property(p => p.Username).HasMaxLength(30);
            person.HasIndex(p => p.Username).IsUnique();
            person.Property(p => p.ProgramStart).HasDefaultValue(new DateOnly(2026, 1, 5)); // Any Monday would do.
        });

        var movement = modelBuilder.Entity<Movement>();
        movement.Property(m => m.Name).HasMaxLength(DayInput.MovementLength);
        movement.HasIndex(m => new { m.OwnerId, m.Key }).IsUnique();

        var day = modelBuilder.Entity<DayTemplate>();
        day.HasIndex(d => d.OwnerId);
        day.Property(d => d.Title).HasMaxLength(DayInput.TitleLength);
        day.Property(d => d.UpdatedAtUtc).IsConcurrencyToken(); // Refuses an edit of a version that has changed since.

        var week = modelBuilder.Entity<ProgramWeek>();
        week.HasOne<Person>().WithMany().HasForeignKey(w => w.OwnerId).OnDelete(DeleteBehavior.Cascade);
        week.HasMany(w => w.Days).WithOne().HasForeignKey(d => d.WeekId).OnDelete(DeleteBehavior.Cascade);
        week.HasMany(w => w.Movements).WithOne().HasForeignKey(p => p.WeekId).OnDelete(DeleteBehavior.Cascade);

        var programDay = modelBuilder.Entity<ProgramDay>();
        programDay.HasIndex(d => new { d.WeekId, d.Weekday }).IsUnique();

        // Deleting a day template leaves rest days.
        programDay.HasOne<DayTemplate>().WithMany().HasForeignKey(d => d.DayTemplateId).OnDelete(DeleteBehavior.Cascade);

        var planned = modelBuilder.Entity<PlannedMovement>();
        planned.HasIndex(p => new { p.WeekId, p.Weekday, p.DayTemplateId, p.MovementId, p.Repeat }).IsUnique();
        planned.HasOne<DayTemplate>().WithMany().HasForeignKey(p => p.DayTemplateId).OnDelete(DeleteBehavior.Cascade);
        planned.HasOne<Movement>().WithMany().HasForeignKey(p => p.MovementId).OnDelete(DeleteBehavior.Restrict);
        planned.OwnsMany(p => p.Targets, target => target.ToJson()); // Always read and saved with their movement, in order.

        var workout = modelBuilder.Entity<Workout>();
        workout.HasIndex(w => new { w.OwnerId, w.Date });
        workout.HasIndex(w => w.OwnerId).IsUnique().HasFilter("NOT \"IsFinished\""); // One open workout for each person.
        workout.Property(w => w.Title).HasMaxLength(DayInput.TitleLength);
        workout.Property(w => w.UpdatedAtUtc).IsConcurrencyToken(); // Refuses a change to a version that has changed since.
        workout.HasMany(w => w.Movements).WithOne().HasForeignKey(m => m.WorkoutId).OnDelete(DeleteBehavior.Cascade);

        var logged = modelBuilder.Entity<LoggedMovement>();
        logged.HasOne<Movement>().WithMany().HasForeignKey(m => m.MovementId).OnDelete(DeleteBehavior.Restrict);
        logged.OwnsMany(m => m.Targets, target => target.ToJson());
        logged.OwnsMany(m => m.Sets, set => set.ToJson());
    }
}
