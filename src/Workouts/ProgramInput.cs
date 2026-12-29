using System.ComponentModel.DataAnnotations;

namespace Workouts;

/// <summary>The new name of a program.</summary>
public sealed record ProgramInput([Required, StringLength(ProgramInput.NameLength)] string? Name)
{
    /// <summary>The limit is the same as in web/src/programs.ts. Change both together.</summary>
    public const int NameLength = 100;
}

/// <summary>A new program. It starts as a copy of another one, or else with one week of rest days.</summary>
public sealed record NewProgramInput([Required, StringLength(ProgramInput.NameLength)] string? Name, Guid? CopyOf);
