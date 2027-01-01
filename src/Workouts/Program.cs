using LifeSync;
using Microsoft.EntityFrameworkCore;
using Workouts;
using Workouts.Data;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Workouts")
    ?? throw new InvalidOperationException("ConnectionStrings:Workouts is missing.");
builder.Services.AddDbContext<WorkoutsDbContext>(db => db.UseNpgsql(connectionString));
builder.Services.AddValidation(); // Checks what people send against the rules in the files that end in Input.
builder.AddSignIn("__Host-workouts", (services, id, username, cancellationToken) =>
    services.GetRequiredService<WorkoutsDbContext>().SavePersonAsync(id, username, cancellationToken));
builder.AddServiceTokens();

var app = builder.Build();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    // Elsewhere, migrations are a deliberate deployment step.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>().Database.MigrateAsync();
}

app.UseReactPages();
app.MapSignIn();
app.MapChangedDates();
app.MapDays();
app.MapGoal();
app.MapMissed();
app.MapProgram();
app.MapProgress();
app.MapSavedPrograms();
app.MapSessions();
app.MapSuggestions();
app.MapWeights();
app.MapWorkouts();
app.MapReactPages(
    "/week", "/week/{date}", "/missed", "/program", "/program/{week}", "/program/{week}/delete", "/program/{week}/{weekday}",
    "/programs", "/programs/new", "/programs/{id}/edit", "/programs/{id}/delete", "/days/new", "/days/{id}/edit", "/days/{id}/delete",
    "/workouts", "/workouts/{id}", "/workouts/{id}/log", "/workouts/{id}/edit", "/workouts/{id}/delete",
    "/progress", "/progress/{id}",
    "/goal", "/goal/edit", "/goal/numbers", "/goal/delete",
    "/weight", "/weight/delete", "/weight/{date}/delete");
app.Run();

namespace Workouts
{
    /// <summary>Lets the tests find this app.</summary>
    public sealed class AppMarker;
}
