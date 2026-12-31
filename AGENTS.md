# Project map

LifeSync is several web apps, and later their mobile apps, that share one login. This page says where things are.

**The working rules are in [CLAUDE.md](CLAUDE.md). Read them before changing anything.**

## Where to go

Read the page of the area that you work in, and not the others. Then search the folder: file names say what is in them.

| Area | Start at |
|---|---|
| Accounts, signing in, tokens, emails | [src/LoginServer](src/LoginServer/CONTEXT.md) |
| Recipes | [src/Recipes](src/Recipes/CONTEXT.md) |
| Workouts, goals, body weight | [src/Workouts](src/Workouts/CONTEXT.md) |
| What every app shares: sign-in, layout, fields, saving | [src/Shared](src/Shared/CONTEXT.md) |
| Tests, and a temporary copy of the apps | [tests](tests/CONTEXT.md) |
| The smallest app that signs people in | [SampleApp](samples/SampleApp/Program.cs) |
| Changing a database | [docs/reference/database.md](docs/reference/database.md) |
| How to run and test the apps | [README.md](README.md) |
| Checks on GitHub, and the review before each push | [.github/workflows](.github/workflows) and [change-reviewer.md](.claude/agents/change-reviewer.md) |
| Packages, after asking (rule 8) | [Directory.Packages.props](Directory.Packages.props) for .NET, [package.json](package.json) for React |
| Code style | [.editorconfig](.editorconfig) for C#, [eslint.config.js](eslint.config.js) for React |
| What is planned | [docs/roadmap.md](docs/roadmap.md) |
| Why something is as it is | [docs/decisions](docs/decisions/README.md) |

## Easy to get wrong

- Each new app or service gets its own folder in `src`, with a `CONTEXT.md`, and keeps its own data.
- Every stored item gets a version 7 UUID as its ID, never a counted number or a fully random UUID. See
  [decision 7](docs/decisions/0007-version-7-ids.md).
- A form and its server have the same limits. Change both together.

When a folder or file is added, moved or removed, update this page or the `CONTEXT.md` that names it.
