# Platform

[![CI](https://github.com/DylanMahaffey/LifeSync/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/DylanMahaffey/LifeSync/actions/workflows/ci.yml)

A central login for several web apps, and later their mobile apps. Back-end services live in `src`.

| To... | See |
|---|---|
| Find where something is, and the working rules | [AGENTS.md](AGENTS.md) |
| See what is planned, and what is built | [Roadmap](docs/roadmap/CONTEXT.md) |
| Know why it is built this way | [Decisions](docs/decisions/README.md) |
| Change a database | [Database](docs/reference/database.md) |
| Add an app | [Add an app](docs/reference/add-an-app.md) |
| Know what GitHub checks, and run it yourself | [GitHub checks](docs/reference/github-checks.md) |
| Put it online, and know its limits | [Production](docs/reference/production.md) |

## Run it

Needs the .NET 10 SDK, Docker Desktop, and Node.js 26. Once per computer, trust the local HTTPS certificate:

    dotnet dev-certs https --trust

Start PostgreSQL. It keeps running in the background until `docker compose down`:

    docker compose up -d --wait

Then, each in its own terminal:

    dotnet run --project src/LoginServer
    dotnet run --project samples/SampleApp
    dotnet run --project src/Recipes
    dotnet run --project src/Workouts
    dotnet run --project src/Calendar

Open https://localhost:7101 for the sample app, https://localhost:7201 for recipes, https://localhost:7301 for
workouts, or https://localhost:7401 for the calendar. In development, emails (such as the confirmation link) are printed in the login server's terminal. Data survives restarts; `docker compose down --volumes` deletes it.

## Test it

    dotnet test --solution Platform.slnx
    npm test

The second command tests the React pages of every app in a simulated browser, using Vitest. It needs a build first.

Docker must be running for the first. Its tests start their own temporary PostgreSQL and never touch your development data.

When a change only touches one app, its own tests are enough. [Review and test](docs/workflow/03-review-and-test.md) shows
how to run them, and which changes need every test.

The [page about the tests](tests/CONTEXT.md) says where each kind is, and how to use Chrome instead of Edge.

## Lint it

Every build checks the code against .NET's recommended rules and `.editorconfig`, and fails on any problem. To fix
formatting and most style problems automatically:

    dotnet format Platform.slnx

The rules also reject most dead code: unused private members, parameters, values and `using` lines, internal classes
that are never created, and unreachable code. They can't detect public or internal methods that nothing calls.

ESLint checks the React code, including mistakes that need type information, such as a request nobody waits for. Its
rules are in `eslint.config.js`. After a build:

    npm run lint

## Try changes on a temporary copy

    node tests/temporary-apps.mjs

This runs the recipe app at https://localhost:7211, the workout app at https://localhost:7311, the calendar at
https://localhost:7411, the sample app at https://localhost:7111 and the login server at https://localhost:7011, with new, empty databases, next to your own copy.
It also creates an account to sign in with, and prints its email address and password.
Ctrl+C stops them and deletes the databases.
It needs Docker.

Claude uses it to check changes in a real browser once a day, following
`.claude/skills/browser-check/SKILL.md`.
