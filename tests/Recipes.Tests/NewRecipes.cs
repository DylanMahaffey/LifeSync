using System.Net.Http.Json;

namespace Recipes.Tests;

/// <summary>What the tests that add recipes share.</summary>
internal static class NewRecipes
{
    public const string Address = "/api/recipes";

    public static Task<HttpResponseMessage> SendRecipeAsync(this HttpClient http, object recipe, Guid? id = null) =>
        http.PostAsJsonAsync(Address, new { id = id ?? Guid.CreateVersion7(), recipe }, TestContext.Current.CancellationToken);
}
