using LifeSync.Tests;

namespace Calendar.Tests;

public class CalendarTests(AppFactory<AppMarker> app)
    : StartTests<AppMarker>(app, "LifeSync Calendar"), IClassFixture<AppFactory<AppMarker>>;
