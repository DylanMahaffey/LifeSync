using Microsoft.EntityFrameworkCore;

namespace Workouts.Data;

public class WorkoutsDbContext(DbContextOptions<WorkoutsDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<DayTemplate> Days => Set<DayTemplate>();

    /// <summary>Remembers the username that the login server gave, each time someone signs in.</summary>
    public Task SavePersonAsync(Guid id, string username, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""
            INSERT INTO "People" ("Id", "Username") VALUES ({id}, {username})
            ON CONFLICT ("Id") DO UPDATE SET "Username" = EXCLUDED."Username"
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

    private static string MakeKey(string name) => name.Normalize().ToLowerInvariant();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Person>(person =>
        {
            person.Property(p => p.Id).ValueGeneratedNever();
            person.Property(p => p.Username).HasMaxLength(30);
            person.HasIndex(p => p.Username).IsUnique();
        });

        var movement = modelBuilder.Entity<Movement>();
        movement.Property(m => m.Name).HasMaxLength(DayInput.MovementLength);
        movement.HasIndex(m => new { m.OwnerId, m.Key }).IsUnique();

        var day = modelBuilder.Entity<DayTemplate>();
        day.HasIndex(d => d.OwnerId);
        day.Property(d => d.Title).HasMaxLength(DayInput.TitleLength);
        day.Property(d => d.UpdatedAtUtc).IsConcurrencyToken(); // Refuses an edit of a version that has changed since.
    }
}
