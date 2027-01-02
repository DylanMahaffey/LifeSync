using Microsoft.EntityFrameworkCore;

namespace Calendar.Data;

public class CalendarDbContext(DbContextOptions<CalendarDbContext> options) : DbContext(options)
{
    public DbSet<GoogleConnection> GoogleConnections => Set<GoogleConnection>();

    /// <summary>Stores someone's connection to Google, in place of an earlier one.</summary>
    public Task SaveGoogleConnectionAsync(Guid personId, string encryptedRefreshToken, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""
            INSERT INTO "GoogleConnections" ("PersonId", "EncryptedRefreshToken") VALUES ({personId}, {encryptedRefreshToken})
            ON CONFLICT ("PersonId") DO UPDATE SET "EncryptedRefreshToken" = EXCLUDED."EncryptedRefreshToken"
            """, cancellationToken);
}
