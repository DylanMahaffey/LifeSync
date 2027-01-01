using Calendar;
using LifeSync;

var builder = WebApplication.CreateBuilder(args);
builder.AddSignIn("__Host-calendar");
builder.AddWorkouts();

var app = builder.Build();
app.UseReactPages();
app.MapSignIn();
app.MapWorkouts();
app.MapReactPages("/weeks/{date}");
app.Run();

namespace Calendar
{
    /// <summary>Lets the tests find this app.</summary>
    public sealed class AppMarker;
}
