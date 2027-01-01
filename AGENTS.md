# LifeSync

Several web apps, and later their mobile apps, that share one login. This page has the working rules, and says where
things are. Claude reads it at the start of every session.

## Working rules

Add, edit or delete rules freely: whatever is written here is what applies. The details are in the page of each step.
Read that page before you start the step: [plan](docs/workflow/01-plan.md), [build](docs/workflow/02-build.md),
[review and test](docs/workflow/03-review-and-test.md), [push](docs/workflow/04-push.md).

1. **Plan before changing code.** No code is edited until the user approves the plan.
2. **Show the blast radius.** Score each change small, medium or high, and say what it could affect.
3. **Review, then run the affected tests** before every push. A separate agent reviews each change to code or to what a
   document means.
4. **Write detailed commit messages:** a summary line, why, and what changed in each file.
5. **Keep commits small.** Each one has one purpose.
6. **Use branches and pull requests.** Nothing goes straight to `main`.
7. **Add tests with every change.** Every bug fix gets a test that would have caught the bug.
8. **Ask before adding packages.**
9. **No dead code.** Remove what nothing uses.
10. **No duplicate code.** Look for existing code first.
11. **No secrets or known vulnerabilities.** Never build SQL, commands, file paths or HTML by joining in user input.
12. **Stop after 4 tries.** If the same thing fails 4 times, say what was tried and ask how to go on.
13. **Check changes in a real browser once a day**, before the first push that changes what an app does or shows.
14. **Every page is accessible.** It meets [WCAG 2.2 level AA](docs/reference/accessibility.md).
15. **Use tokens sparingly.** Each feature gets a session of its own. Search first, then read only the parts that are
    needed, and don't print whole files, logs or test results when a few lines will do. Steps that are repeated by hand
    become a script. This never replaces a plan, a review or a test.

## Where to go

Read the page of the area that you work in, and not the others. Then search the folder: file names say what is in them.

| Area | Start at |
|---|---|
| Accounts, signing in, tokens, emails | [src/LoginServer](src/LoginServer/CONTEXT.md) |
| Recipes | [src/Recipes](src/Recipes/CONTEXT.md) |
| Workouts, goals, body weight | [src/Workouts](src/Workouts/CONTEXT.md) |
| Calendar, the weekly planner | [src/Calendar](src/Calendar/CONTEXT.md) |
| What every app shares: sign-in, layout, fields, saving | [src/Shared](src/Shared/CONTEXT.md) |
| Tests, and a temporary copy of the apps | [tests](tests/CONTEXT.md) |
| The smallest app that signs people in | [SampleApp](samples/SampleApp/Program.cs) |
| Changing a database | [docs/reference/database.md](docs/reference/database.md) |
| Connecting to Google Calendar | [docs/reference/google-calendar.md](docs/reference/google-calendar.md) |
| Adding an app | [docs/reference/add-an-app.md](docs/reference/add-an-app.md) |
| Settings for production, and known limits | [docs/reference/production.md](docs/reference/production.md) |
| How to run and test the apps | [README.md](README.md) |
| Checks on GitHub | [docs/reference/github-checks.md](docs/reference/github-checks.md) |
| Packages, after asking (rule 8) | [Directory.Packages.props](Directory.Packages.props) for .NET, [package.json](package.json) for React |
| Code style | [.editorconfig](.editorconfig) for C#, [eslint.config.js](eslint.config.js) for React |
| Changing these documents | [docs/CONTEXT.md](docs/CONTEXT.md) |
| What is planned | [docs/roadmap](docs/roadmap/CONTEXT.md) |
| Why something is as it is | [docs/decisions](docs/decisions/README.md) |

## Easy to get wrong

- Each new app or service gets its own folder in `src`, with a `CONTEXT.md`, and keeps its own data. Only the
  login server reads the login database.
- Every stored item gets a version 7 UUID as its ID, never a counted number or a fully random UUID. See
  [decision 7](docs/decisions/0007-version-7-ids.md).
- A form and its server have the same limits. Change both together.

When a folder or file is added, moved or removed, update this page or the `CONTEXT.md` of its area.
