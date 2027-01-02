using System.Text.Json;
using System.Text.Json.Serialization;
using LifeSync;
using Microsoft.EntityFrameworkCore;
using Recipes;
using Recipes.Data;
using Recipes.Foods;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Recipes")
    ?? throw new InvalidOperationException("ConnectionStrings:Recipes is missing.");
builder.Services.AddDbContext<RecipesDbContext>(db => db.UseNpgsql(connectionString));
builder.Services.AddValidation(); // Checks what people send against the rules on each input, such as RecipeInput.
builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(
    new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));
builder.AddSignIn("__Host-recipes", (services, id, username, cancellationToken) =>
    services.GetRequiredService<RecipesDbContext>().SavePersonAsync(id, username, cancellationToken));

var app = builder.Build();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    // Elsewhere, migrations are a deliberate deployment step. Missing addresses can't exist there: the first deployment
    // already has them.
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<RecipesDbContext>();
    await db.Database.MigrateAsync();
    await db.AddMissingAddressesAsync(app.Lifetime.ApplicationStopping);
}

app.UseReactPages();
app.MapSignIn();
app.MapRecipes();
app.MapFoods();
app.MapMeals();
app.MapReactPages(
    "/recipes/new",
    "/recipes/{username}",
    "/recipes/{username}/{slug}",
    "/recipes/{username}/{slug}/edit",
    "/recipes/{username}/{slug}/delete",
    "/meals",
    "/meals/next",
    "/meals/{date}/new",
    "/meals/{id}/edit",
    "/meals/{id}/delete");
app.Run();

namespace Recipes
{
    /// <summary>Lets the end-to-end tests find this app.</summary>
    public sealed class AppMarker;
}
