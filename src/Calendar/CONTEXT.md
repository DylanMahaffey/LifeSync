# Calendar: a .NET server, with React pages in `web`

What it should do is in the [roadmap](../../docs/roadmap/calendar.md). Its database only holds, for
people who connected Google, the access to it and which of their calendars show.

| To change | Go to |
|---|---|
| Which address shows which page | [routes.tsx](web/src/routes.tsx) and [Program.cs](Program.cs) |
| The week | [WeekPage.tsx](web/src/WeekPage.tsx). The cards of its days are in [Week.tsx](../Shared/web/Week.tsx) |
| What it shows of the workouts | [workouts.ts](web/src/workouts.ts) and [WorkoutEndpoints.cs](WorkoutEndpoints.cs), which asks [SessionEndpoints.cs](../Workouts/SessionEndpoints.cs) in the workout app |
| Connecting Google Calendar, and disconnecting it | [GoogleEndpoints.cs](GoogleEndpoints.cs) and [GooglePage.tsx](web/src/GooglePage.tsx). To try it, [set it up](../../docs/reference/google-calendar.md) first |
| Choosing which Google calendars show | [GoogleCalendars.cs](GoogleCalendars.cs) and [GoogleCalendars.tsx](web/src/GoogleCalendars.tsx) |
| How it asks Google | [GoogleApi.cs](GoogleApi.cs) |
| What it shows of Google Calendar | [googleEvents.ts](web/src/googleEvents.ts) and [GoogleEvents.cs](GoogleEvents.cs) |
| What it stores | [Data](Data), and [how to change it](../../docs/reference/database.md) |
| How it gets tokens to ask other apps | [ServiceTokens.cs](ServiceTokens.cs) |

**Tests:** pages next to their file, the server in [tests/Calendar.Tests](../../tests/Calendar.Tests), and
`CalendarTests.cs` in the browser tests.

## Easy to get wrong

- The workout app's answer goes to the page as it is, so its `SessionDay` and the one in `workouts.ts` have to match.
- Google's events are never stored or logged. Only ask Google for the fields that the week shows.
- [WeekPage.tsx](web/src/WeekPage.tsx) offers only weeks that the workout app answers for. The limits are in
  [DateLimits.cs](../Shared/DateLimits.cs) and [WeekInput.cs](../Workouts/WeekInput.cs).
- The login server's tokens are in the sign-in cookie. Each of its refresh tokens works once, so the browser has to get the
  new cookie before anything slow, such as asking the other app. Nothing else may write that cookie after signing in, or it
  can put used tokens back. Google's token is in the database, and stays the same.
- The workout app shows its week with the same `Week.tsx`, so a change to it affects both.
- The build makes `wwwroot`. Change `web` instead.
- Each new address in `routes.tsx` must also be listed in `Program.cs`, and its page in the
  [accessibility tests](../../tests/CONTEXT.md).
