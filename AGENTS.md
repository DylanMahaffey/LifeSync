# Project map

LifeSync is several web apps, and later their mobile apps, that share one login. So far it has the login server, the
recipe app, the start of the workout app, and a small sample app. This page says where things are. [README.md](README.md) says how to run and test them.

**The working rules are in [CLAUDE.md](CLAUDE.md). Read them before changing anything.**

## Where to go

Each row is an area. File names say what is in them, so search the folder for the rest.

| Area | Where |
|---|---|
| Accounts: signing up, signing in, profiles, usernames, emails | [src/LoginServer](src/LoginServer): pages in `Pages/Account`, shared logic and the words of emails in `Accounts`, sending in `Email` |
| How apps sign people in, and what tokens contain | [OpenId](src/LoginServer/OpenId) in the login server, and [SignIn.cs](src/Shared/SignIn.cs) in the apps. [SampleApp](samples/SampleApp/Program.cs) is a small example with its own code |
| Server settings, rate limits, security headers | [Hosting](src/LoginServer/Hosting) in the login server, and [ReactPages.cs](src/Shared/ReactPages.cs) in the apps |
| What every app shares | [src/Shared](src/Shared) for the servers. [src/Shared/web](src/Shared/web) for layout, styles, fields, suggestions, saving (`useForm.ts`) and deleting |
| The recipe app's pages | [src/Recipes/web/src](src/Recipes/web/src). `routes.tsx` says which address shows which page |
| The recipe app's server | [src/Recipes](src/Recipes): requests in `RecipeEndpoints.cs`, limits in `RecipeInput.cs`, links, macros and addresses in files of their own, the food search in `Foods` |
| The workout app's pages | [src/Workouts/web/src](src/Workouts/web/src). `routes.tsx` says which address shows which page |
| The workout app's server | [src/Workouts](src/Workouts): each area has `...Endpoints.cs` for requests and `...Input.cs` for limits. Suggestions after a program are in `Progression.cs` and `Rounds.cs` |
| Calories and protein | [Nutrition.cs](src/Workouts/Nutrition.cs), after reading [decision 13](docs/decisions/0013-calories-and-protein.md) |
| What is stored | The `Data` folder of the login server or the app, then add a migration as the README shows |
| Tests of servers | [tests](tests): `LoginServer.Tests`, `Recipes.Tests` and `Workouts.Tests` |
| Tests of React pages | Next to the page, named `<Page>.test.tsx` |
| Tests in a browser | [tests/EndToEnd.Tests](tests/EndToEnd.Tests). Add each new page to `AccessibilityTests.cs`, and everything new that people can add to `LostAnswerTests.cs` |
| Trying a change without touching real data | [temporary-apps.mjs](tests/temporary-apps.mjs) |
| Checks on GitHub, and the review before each push | [.github/workflows](.github/workflows) and [change-reviewer.md](.claude/agents/change-reviewer.md) |
| Packages, after asking (rule 8) | [Directory.Packages.props](Directory.Packages.props) for .NET, [package.json](package.json) for React |
| Code style | [.editorconfig](.editorconfig) for C#, [eslint.config.js](eslint.config.js) for React |
| What is planned, and why things are as they are | [docs/roadmap.md](docs/roadmap.md) and [docs/decisions](docs/decisions/README.md) |

## Change these together

- **Limits:** a form and its server have the same ones, such as `goal.ts` and `GoalInput.cs`, or `macros.ts` and
  `RecipeInput.cs`.
- **Units of recipes:** [recipes.ts](src/Recipes/web/src/recipes.ts) and [Recipe.cs](src/Recipes/Data/Recipe.cs).
- **IDs that a page makes:** [ids.ts](src/Shared/web/ids.ts) and [NewIdAttribute.cs](src/Shared/NewIdAttribute.cs).
- **What people agree to before anything about their body is stored:** `GoalForm.tsx` and `WeightPage.tsx`. Then raise
  the version in [agreement.ts](src/Workouts/web/src/agreement.ts) and [Agreement.cs](src/Workouts/Agreement.cs).

## Easy to get wrong

- Each new app or service gets its own folder in `src` and keeps its own data. Only the login server reads the login
  database.
- Code in `src/Shared` is part of every app that uses it, so it knows nothing about recipes or any other app's data. See
  [decision 10](docs/decisions/0010-shared-code.md).
- Every stored item gets a version 7 UUID as its ID, never a counted number or a fully random UUID. See
  [decision 7](docs/decisions/0007-version-7-ids.md).
- The `wwwroot` folder of the recipe and workout apps is made by the build. Change their `web` folder instead.
- Each new address in an app's `routes.tsx` must also be listed in its `Program.cs`.
- Tests use a real PostgreSQL in Docker, so Docker must be running.
- Emails are printed in the login server's terminal during development, never sent.

Update this page when a folder is added, moved or removed.
