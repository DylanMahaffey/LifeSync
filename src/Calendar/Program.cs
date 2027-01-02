using Calendar;
using Calendar.Data;
using LifeSync;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var local = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");

var connectionString = builder.Configuration.GetConnectionString("Calendar")
    ?? throw new InvalidOperationException("ConnectionStrings:Calendar is missing.");
builder.Services.AddDbContext<CalendarDbContext>(db => db.UseNpgsql(connectionString));

// Keys that protect cookies and the stored access to Google
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("Calendar");
if (builder.Configuration["Calendar:DataProtectionKeysPath"] is { } keysPath)
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}
else if (!local)
{
    throw new InvalidOperationException("Calendar:DataProtectionKeysPath is required outside development.");
}

builder.AddSignIn("__Host-calendar");
builder.AddWorkouts();
builder.AddGoogle();

var app = builder.Build();

if (local)
{
    // Elsewhere, migrations are a deliberate deployment step.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<CalendarDbContext>().Database.MigrateAsync();
}

app.UseReactPages();
app.MapSignIn();
app.MapWorkouts();
app.MapGoogle();
app.MapGoogleCalendars();
app.MapGoogleEvents();
app.MapReactPages("/weeks/{date}", "/google");
app.Run();

namespace Calendar
{
    /// <summary>Lets the tests find this app.</summary>
    public sealed class AppMarker;
}
