using System.ComponentModel.DataAnnotations;

namespace Calendar.Data;

/// <summary>Lets the calendar read someone's Google calendar until they disconnect it. Their events aren't stored.</summary>
public class GoogleConnection
{
    /// <summary>Google's own word for the main calendar of whoever asks.</summary>
    public const string MainCalendar = "primary";

    /// <summary>The ID that the login server gave to the person.</summary>
    [Key]
    public required Guid PersonId { get; set; }

    /// <summary>What Google gives new access tokens for. Encrypted, so that the database alone gives nobody access.</summary>
    public required string EncryptedRefreshToken { get; set; }

    /// <summary>The calendars that show in the week. An ID can be the email address of someone who shares theirs.</summary>
    public required string[] CalendarIds { get; set; }
}
