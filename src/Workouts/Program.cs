using LifeSync;
using Microsoft.EntityFrameworkCore;
using Workouts.Data;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Workouts")
    ?? throw new InvalidOperationException("ConnectionStrings:Workouts is missing.");
builder.Services.AddDbContext<WorkoutsDbContext>(db => db.UseNpgsql(connectionString));
builder.AddSignIn("__Host-workouts", (services, id, username, cancellationToken) =>
    services.GetRequiredService<WorkoutsDbContext>().SavePersonAsync(id, username, cancellationToken));

var app = builder.Build();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    // Elsewhere, migrations are a deliberate deployment step.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<WorkoutsDbContext>().Database.MigrateAsync();
}

app.UseReactPages();
app.MapSignIn();
app.MapReactPages();
app.Run();

namespace Workouts
{
    /// <summary>Lets the tests find this app.</summary>
    public sealed class AppMarker;
}
