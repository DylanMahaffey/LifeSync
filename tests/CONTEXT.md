# Tests: of the servers, and in a real browser

Rule 3 says [which tests a change needs](../docs/workflow/03-review-and-test.md).

| Tests of | Where |
|---|---|
| A server | [LoginServer.Tests](LoginServer.Tests), [Recipes.Tests](Recipes.Tests), [Workouts.Tests](Workouts.Tests) and [Calendar.Tests](Calendar.Tests). [AppFactory.cs](Recipes.Tests/AppFactory.cs) runs an app in memory, and [DatabaseAppFactory.cs](Recipes.Tests/DatabaseAppFactory.cs) one with a database. [StartTests.cs](Calendar.Tests/StartTests.cs) has the tests that the calendar and the workout app share |
| A React page | Next to the page, named `<Page>.test.tsx` |
| Everything together, in a browser | [EndToEnd.Tests](EndToEnd.Tests). [Apps.cs](EndToEnd.Tests/Apps.cs) starts the apps and the browser |
| Signing in with many people at once | [load/sign-in.js](load/sign-in.js) |

[temporary-apps.mjs](temporary-apps.mjs) runs the apps with empty databases, to try a change without touching real data.

## Easy to get wrong

- Tests use a real PostgreSQL in Docker, so Docker must be running.
- Browser tests use the installed Microsoft Edge. Set `E2E_BROWSER=chrome` to use Chrome.
- Add each new page to [AccessibilityTests.cs](EndToEnd.Tests/AccessibilityTests.cs).
- Add everything new that people can add to [LostAnswerTests.cs](EndToEnd.Tests/LostAnswerTests.cs).
