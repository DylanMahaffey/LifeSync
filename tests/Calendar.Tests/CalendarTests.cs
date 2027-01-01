using System.Net;
using LifeSync.Tests;

namespace Calendar.Tests;

public class CalendarTests(CalendarFactory app)
    : StartTests<AppMarker>(app, "LifeSync Calendar"), IClassFixture<CalendarFactory>
{
    [Fact]
    public async Task Another_week_has_an_address_of_its_own() => Assert.Equal(
        HttpStatusCode.OK, (await App.SignedIn().GetAsync("/weeks/2026-12-28", TestContext.Current.CancellationToken)).StatusCode);
}
