using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Workouts.Data;

public class WorkoutsDbContext(DbContextOptions<WorkoutsDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<DayTemplate> Days => Set<DayTemplate>();
    public DbSet<SavedProgram> Programs => Set<SavedProgram>();
    public DbSet<ProgramWeek> ProgramWeeks => Set<ProgramWeek>();
    public DbSet<ProgramDay> ProgramDays => Set<ProgramDay>();
    public DbSet<PlannedMovement> PlannedMovements => Set<PlannedMovement>();
    public DbSet<ChangedDate> ChangedDates => Set<ChangedDate>();
    public DbSet<Workout> Workouts => Set<Workout>();
    public DbSet<LoggedMovement> LoggedMovements => Set<LoggedMovement>();
    public DbSet<Goal> Goals => Set<Goal>();
    public DbSet<BodyWeight> BodyWeights => Set<BodyWeight>();

    /// <summary>
    /// Remembers the username that the login server gave, each time someone signs in, and gives new people a program
    /// with one week. Both happen in one transaction. The first part locks the person, so that they never get two.
    /// </summary>
    public Task SavePersonAsync(Guid id, string username, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""
            INSERT INTO "People" ("Id", "Username") VALUES ({id}, {username})
            ON CONFLICT ("Id") DO UPDATE SET "Username" = EXCLUDED."Username";
            WITH added AS (
                INSERT INTO "Programs" ("Id", "OwnerId", "Name", "IsCurrent") SELECT {Guid.CreateVersion7()}, {id}, 'My program', true
                WHERE NOT EXISTS (SELECT 1 FROM "Programs" WHERE "OwnerId" = {id}) RETURNING "Id")
            INSERT INTO "ProgramWeeks" ("Id", "ProgramId") SELECT {Guid.CreateVersion7()}, "Id" FROM added
            """, cancellationToken);

    /// <summary>
    /// Locks the person, so that two changes to their programs at the same time wait for each other. Always do this before
    /// locking anything else, or two changes could each wait for what the other has locked.
    /// </summary>
    public Task<Person> LockPersonAsync(Guid id, CancellationToken cancellationToken) =>
        People.FromSql($"""SELECT * FROM "People" WHERE "Id" = {id} FOR UPDATE""").SingleAsync(cancellationToken);

    /// <summary>
    /// Whether something couldn't be saved because it was changed at the same moment, or because someone else's has its ID.
    /// </summary>
    public static bool IsConflict(DbUpdateException failure) => failure is DbUpdateConcurrencyException
        || failure.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>
    /// Locks the person's day templates, so that none can be deleted until this is done. Deleting one also deletes days and
    /// numbers, which would get in the way of copying or deleting those of a week.
    /// </summary>
    public Task<int> KeepTemplatesAsync(Guid ownerId, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""SELECT 1 FROM "Days" WHERE "OwnerId" = {ownerId} FOR KEY SHARE""", cancellationToken);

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
            FROM "ProgramWeeks" AS week JOIN "Programs" AS program ON program."Id" = week."ProgramId"
            JOIN "Days" AS day ON day."OwnerId" = program."OwnerId"
            WHERE week."Id" = {weekId} AND day."Id" = {dayId} AND program."OwnerId" = {ownerId} FOR KEY SHARE OF week, day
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

        var program = modelBuilder.Entity<SavedProgram>();
        program.Property(p => p.Name).HasMaxLength(ProgramInput.NameLength);
        program.HasIndex(p => p.OwnerId);
        program.HasIndex(p => p.OwnerId, "IX_Programs_Current").IsUnique().HasFilter("\"IsCurrent\""); // One for each person.
        program.HasOne<Person>().WithMany().HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.Cascade);
        program.HasMany(p => p.Weeks).WithOne().HasForeignKey(w => w.ProgramId).OnDelete(DeleteBehavior.Cascade);

        var week = modelBuilder.Entity<ProgramWeek>();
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

        var changedDate = modelBuilder.Entity<ChangedDate>();
        changedDate.HasIndex(c => new { c.ProgramId, c.Date }).IsUnique();
        changedDate.HasOne<SavedProgram>().WithMany().HasForeignKey(c => c.ProgramId).OnDelete(DeleteBehavior.Cascade);

        // Deleting a day template goes back to what the program says. Null would make it a rest day.
        changedDate.HasOne<DayTemplate>().WithMany().HasForeignKey(c => c.DayTemplateId).OnDelete(DeleteBehavior.Cascade);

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

        var goal = modelBuilder.Entity<Goal>();
        goal.HasIndex(g => g.OwnerId).IsUnique();
        goal.HasOne<Person>().WithMany().HasForeignKey(g => g.OwnerId).OnDelete(DeleteBehavior.Cascade);

        // As words, so that a new choice in between doesn't change what is stored.
        goal.Property(g => g.Kind).HasConversion<string>();
        goal.Property(g => g.Pace).HasConversion<string>();
        goal.Property(g => g.Activity).HasConversion<string>();
        goal.Property(g => g.Formula).HasConversion<string>();

        var bodyWeight = modelBuilder.Entity<BodyWeight>();
        bodyWeight.HasIndex(w => new { w.OwnerId, w.Date }).IsUnique();
        bodyWeight.HasOne<Person>().WithMany().HasForeignKey(w => w.OwnerId).OnDelete(DeleteBehavior.Cascade);
    }
}
