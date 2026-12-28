using Microsoft.EntityFrameworkCore;

namespace Workouts.Data;

public class WorkoutsDbContext(DbContextOptions<WorkoutsDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();

    /// <summary>Remembers the username that the login server gave, each time someone signs in.</summary>
    public Task SavePersonAsync(Guid id, string username, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""
            INSERT INTO "People" ("Id", "Username") VALUES ({id}, {username})
            ON CONFLICT ("Id") DO UPDATE SET "Username" = EXCLUDED."Username"
            """, cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Person>(person =>
        {
            person.Property(p => p.Id).ValueGeneratedNever();
            person.Property(p => p.Username).HasMaxLength(30);
            person.HasIndex(p => p.Username).IsUnique();
        });
}
