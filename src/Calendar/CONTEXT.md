# Calendar: a .NET server, with React pages in `web`

What it should do is in the [roadmap](../../docs/roadmap/calendar.md). It stores nothing, so it has no database.

| To change | Go to |
|---|---|
| Which address shows which page | [routes.tsx](web/src/routes.tsx) and [Program.cs](Program.cs) |
| The week | [WeekPage.tsx](web/src/WeekPage.tsx). The cards of its days are in [Week.tsx](../Shared/web/Week.tsx) |

**Tests:** pages next to their file, the server in [tests/Calendar.Tests](../../tests/Calendar.Tests), and
`CalendarTests.cs` in the browser tests.

## Easy to get wrong

- The workout app shows its week with the same `Week.tsx`, so a change to it affects both.
- The build makes `wwwroot`. Change `web` instead.
- Each new address in `routes.tsx` must also be listed in `Program.cs`, and its page in the
  [accessibility tests](../../tests/CONTEXT.md).
