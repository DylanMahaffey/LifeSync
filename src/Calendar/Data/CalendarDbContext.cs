using Microsoft.EntityFrameworkCore;

namespace Calendar.Data;

public class CalendarDbContext(DbContextOptions<CalendarDbContext> options) : DbContext(options)
{
    public DbSet<GoogleConnection> GoogleConnections => Set<GoogleConnection>();

    /// <summary>The encrypted refresh token of someone's connection to Google. Null when they have none.</summary>
    public Task<string?> FindGoogleTokenAsync(Guid personId, CancellationToken cancellationToken) =>
        GoogleConnections.Where(connection => connection.PersonId == personId)
            .Select(connection => connection.EncryptedRefreshToken).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Stores someone's connection to Google, in place of an earlier one.</summary>
    public Task SaveGoogleConnectionAsync(Guid personId, string encryptedRefreshToken, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""
            INSERT INTO "GoogleConnections" ("PersonId", "EncryptedRefreshToken") VALUES ({personId}, {encryptedRefreshToken})
            ON CONFLICT ("PersonId") DO UPDATE SET "EncryptedRefreshToken" = EXCLUDED."EncryptedRefreshToken"
            """, cancellationToken);
}
