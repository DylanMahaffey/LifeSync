# Shared code: what every app needs

Part of every app that uses it, so it knows nothing about recipes or any other app's data. See
[decision 10](../../docs/decisions/0010-shared-code.md).

| To change | Go to |
|---|---|
| How the apps sign people in | [SignIn.cs](SignIn.cs). The sample app has its own code |
| How the apps send their pages, and their security headers | [ReactPages.cs](ReactPages.cs) |
| Limits on dates that a page sends | [DateLimits.cs](DateLimits.cs). The workout app has more in [WeekInput.cs](../Workouts/WeekInput.cs) |
| How a web address is made from a title | [Slugs.cs](Slugs.cs) |
| Layout, landing page and styles | [web](web): `Layout.tsx`, `LandingPage.tsx`, `styles.css` |
| Form fields, and suggestions while typing | [Field.tsx](web/Field.tsx) and [SuggestingInput.tsx](web/SuggestingInput.tsx) |
| How forms are saved, and things deleted | [useForm.ts](web/useForm.ts) and [DeletePage.tsx](web/DeletePage.tsx) |
| Dates, and a week with a card for each day | [dates.ts](web/dates.ts) and [Week.tsx](web/Week.tsx) |
| How pages talk to their server | [server.ts](web/server.ts) |
| How an app's own pages fit into the layout | [appRoutes.tsx](web/appRoutes.tsx) |

**Tests:** a few React files have tests next to them. The tests of the apps cover the rest, and the server code.

## Change these together

- **IDs that a page makes:** [ids.ts](web/ids.ts) and [NewIdAttribute.cs](NewIdAttribute.cs).
- **How far ahead someone can look:** [DateLimits.cs](DateLimits.cs) and [the calendar's week](../Calendar/web/src/WeekPage.tsx).

## Easy to get wrong

- A change here can affect every app, so it needs every test (rule 3).
