using Microsoft.AspNetCore.Http.HttpResults;

namespace Workouts;

/// <summary>Answers with a reason that the page shows to the person.</summary>
internal static class Refusals
{
    public static ValidationProblem Because(string reason) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["program"] = [reason] });
}
