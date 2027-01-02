using Microsoft.EntityFrameworkCore;

namespace Calendar.Data;

public class CalendarDbContext(DbContextOptions<CalendarDbContext> options) : DbContext(options)
{
    public DbSet<GoogleConnection> GoogleConnections => Set<GoogleConnection>();

    /// <summary>Null when the person isn't connected to Google.</summary>
    public Task<GoogleConnection?> FindGoogleConnectionAsync(Guid personId, CancellationToken cancellationToken) =>
        GoogleConnections.AsNoTracking().SingleOrDefaultAsync(connection => connection.PersonId == personId, cancellationToken);

    /// <summary>
    /// Stores someone's connection to Google, in place of an earlier one. The calendars that they chose stay chosen. At first,
    /// that is their main calendar.
    /// </summary>
    public Task SaveGoogleConnectionAsync(Guid personId, string encryptedRefreshToken, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"""
            INSERT INTO "GoogleConnections" ("PersonId", "EncryptedRefreshToken", "CalendarIds")
            VALUES ({personId}, {encryptedRefreshToken}, {new[] { GoogleConnection.MainCalendar }})
            ON CONFLICT ("PersonId") DO UPDATE SET "EncryptedRefreshToken" = EXCLUDED."EncryptedRefreshToken"
            """, cancellationToken);
}
