using System.Text.Json.Serialization;

namespace Workouts.Data;

[JsonConverter(typeof(JsonStringEnumConverter<GoalKind>))]
public enum GoalKind
{
    LoseWeight,
    LoseFatBuildMuscle,
    Maintain,
    BuildMuscle,
}

/// <summary>How fast someone wants to lose weight.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Pace>))]
public enum Pace
{
    Gentle,
    Standard,
}

/// <summary>How much someone moves on most days, workouts included.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Activity>))]
public enum Activity
{
    Low,
    Moderate,
    High,
    VeryHigh,
}

/// <summary>Which formula for calories to use. It differs between women and men, and people choose what fits them best.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Formula>))]
public enum Formula
{
    ForWomen,
    ForMen,
    Average,
}

/// <summary>
/// What someone wants to reach, and what they told about their body to calculate it. This is health data, so it is only
/// stored after they agreed to that. Everyone has at most one.
/// </summary>
public class Goal
{
    public Guid Id { get; set; }

    /// <summary>The person's ID from the login server. Only they can see it.</summary>
    public required Guid OwnerId { get; set; }

    /// <summary>When they agreed to storing this, and to which version of the text.</summary>
    public DateTime AgreedAtUtc { get; set; }

    public int AgreedTo { get; set; }

    /// <summary>When it was last saved, so that an older page can't undo that.</summary>
    public DateTime UpdatedAtUtc { get; set; }

    public GoalKind Kind { get; set; }

    /// <summary>Only for losing weight.</summary>
    public Pace? Pace { get; set; }

    public int BirthYear { get; set; }

    /// <summary>In centimeters.</summary>
    public decimal Height { get; set; }

    /// <summary>In the unit that it was typed in.</summary>
    public decimal Weight { get; set; }

    public bool InKilograms { get; set; }

    public Activity Activity { get; set; }

    public Formula Formula { get; set; }

    /// <summary>What they chose instead of the calculated calories. Null when they didn't.</summary>
    public int? OwnCalories { get; set; }

    /// <summary>What they chose instead of the calculated grams of protein. Both are null when they didn't.</summary>
    public int? OwnProteinFrom { get; set; }

    public int? OwnProteinTo { get; set; }
}
