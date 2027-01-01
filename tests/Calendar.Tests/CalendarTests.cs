using LifeSync.Tests;

namespace Calendar.Tests;

public class CalendarTests(CalendarFactory app)
    : StartTests<AppMarker>(app, "LifeSync Calendar"), IClassFixture<CalendarFactory>;
