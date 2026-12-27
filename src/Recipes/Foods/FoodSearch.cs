using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using LifeSync;

namespace Recipes.Foods;

/// <summary>A food from the USDA's data. The macros are for 100 grams. Weights says what one "cup" or "clove" weighs, in grams.</summary>
public sealed record Food(
    int Id, string Name, decimal Calories, decimal Protein, decimal Carbs, decimal Fat, IReadOnlyDictionary<string, decimal> Weights)
{
    /// <summary>Whether its weight makes a difference. Salt and water have none.</summary>
    public bool HasMacros() => Calories > 0 || Protein > 0 || Carbs > 0 || Fat > 0;
}

/// <summary>Finds the food that an ingredient is, to calculate macros with.</summary>
public static class FoodSearch
{
    private const int MostResults = 20;

    // Kept in memory, because the data never changes. See make-foods.mjs.
    private static readonly List<(Food Food, string[] Words)> Foods =
        [.. Load().Select(food => (food, SplitWords(food.Name)))];

    private static readonly Dictionary<int, Food> ById = Foods.ToDictionary(food => food.Food.Id, food => food.Food);

    /// <summary>Null when there is no food with this ID.</summary>
    public static Food? Get(int id) => ById.GetValueOrDefault(id);

    public static void MapFoods(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/foods", ([Required, StringLength(200)] string search) => Find(search)).RequireAuthorization();

    /// <summary>
    /// The foods with the most words of the search, best first. Words that no food has don't get in the way, so "extra
    /// virgin olive oil" finds olive oil.
    /// </summary>
    private static IEnumerable<Food> Find(string search)
    {
        string[] words = [.. SplitWords(search).Distinct()];
        var matches = Foods.Select(food => (food.Food, food.Words, Found: FindWords(food.Words, words)))
            .Where(match => match.Found.Count > 0)
            .ToList();
        var most = matches.Select(match => match.Found.Count).DefaultIfEmpty().Max();

        // The names put what matters first, as in "Oil, olive, salad or cooking". Recipes mostly start from raw food, and
        // the USDA weighed everyday foods in the most ways.
        return matches.Where(match => match.Found.Count == most)
            .OrderByDescending(match => match.Found.Count(found => found.IsWhole))
            .ThenBy(match => match.Found.Sum(found => found.Position))
            .ThenByDescending(match => match.Words.Contains("raw"))
            .ThenByDescending(match => match.Food.Weights.Count)
            .ThenBy(match => match.Words.Length)
            .ThenBy(match => match.Food.Name, StringComparer.Ordinal)
            .Take(MostResults)
            .Select(match => match.Food);
    }

    /// <summary>Where each word that was searched for is in a name: as a whole word, or else as the start of one.</summary>
    private static List<(int Position, bool IsWhole)> FindWords(string[] name, string[] words) =>
        [.. words.Select(word => Array.IndexOf(name, word) is >= 0 and var whole
                ? (Position: whole, IsWhole: true)
                : (Position: Array.FindIndex(name, other => other.StartsWith(word, StringComparison.Ordinal)), IsWhole: false))
            .Where(found => found.Position >= 0)];

    private static string[] SplitWords(string text) =>
        [.. Slugs.Simplify(text).Split('-', StringSplitOptions.RemoveEmptyEntries).Select(ToSingular)];

    /// <summary>Roughly, because both sides of a comparison get the same: "berries" is "berry", and "eggs" is "egg".</summary>
    private static string ToSingular(string word) =>
        word.Length <= 3 ? word
        : word.EndsWith("ies", StringComparison.Ordinal) ? $"{word[..^3]}y"
        : word.EndsWith("oes", StringComparison.Ordinal) ? word[..^2]
        : word.EndsWith('s') && !word.EndsWith("ss", StringComparison.Ordinal) ? word[..^1]
        : word;

    private static List<Food> Load()
    {
        using var file = typeof(FoodSearch).Assembly.GetManifestResourceStream("foods.json")!;
        return JsonSerializer.Deserialize<List<Food>>(file, JsonSerializerOptions.Web)!;
    }
}
