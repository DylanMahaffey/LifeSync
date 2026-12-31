namespace Workouts.Data;

/// <summary>Someone who has signed in to this app. The login server decides the ID and the username, and these are copies.</summary>
public class Person
{
    public required Guid Id { get; set; }

    public required string Username { get; set; }

    /// <summary>Whether weights are shown in kilograms, and not in pounds.</summary>
    public bool UsesKilograms { get; set; }

    /// <summary>
    /// A Monday on which the first week of their current program started. Counting on from it tells which week a date is
    /// in, and which rounds are finished. Choosing another week moves it, so it can be before they really began.
    /// </summary>
    public DateOnly ProgramStart { get; set; }

    /// <summary>The day they switched to their current program. Logs from before it say nothing about it. Null when they never switched.</summary>
    public DateOnly? LogsCountFrom { get; set; }

    /// <summary>
    /// The first day of the last round with a workout that was finished before <see cref="ProgramStart"/> was moved, such
    /// as by adding a week. Null when there is no such round of the current program.
    /// </summary>
    public DateOnly? LastRoundStart { get; set; }

    /// <summary>The first day after that round.</summary>
    public DateOnly? LastRoundEnd { get; set; }

    /// <summary>Whether they turned off the suggestions for their next round.</summary>
    public bool HidesSuggestions { get; set; }

    /// <summary>The end of the newest round that they closed the message about. Null when they never did.</summary>
    public DateOnly? SeenRoundEnd { get; set; }

    /// <summary>The start page doesn't ask about missed sessions on this day or before it. Null when they never skipped one.</summary>
    public DateOnly? SkippedUntil { get; set; }

    /// <summary>Whether the start page no longer asks for a goal.</summary>
    public bool HidesGoal { get; set; }

    /// <summary>The version of the text that they agreed to before their weights were stored. Null when they didn't agree.</summary>
    public int? WeightAgreedTo { get; set; }

    public DateTime? WeightAgreedAtUtc { get; set; }

    /// <summary>Remembers the first agreement to store their weights. Null changes nothing.</summary>
    public void AgreeToWeights(int? version, DateTime now)
    {
        if (WeightAgreedTo is null && version is not null)
        {
            (WeightAgreedTo, WeightAgreedAtUtc) = (version, now);
        }
    }
}
