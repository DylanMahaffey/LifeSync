using LifeSync;

var builder = WebApplication.CreateBuilder(args);
builder.AddSignIn("__Host-calendar");

var app = builder.Build();
app.UseReactPages();
app.MapSignIn();
app.MapReactPages();
app.Run();

namespace Calendar
{
    /// <summary>Lets the tests find this app.</summary>
    public sealed class AppMarker;
}
