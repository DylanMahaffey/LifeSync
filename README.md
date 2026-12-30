# Platform

[![CI](https://github.com/DylanMahaffey/LifeSync/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/DylanMahaffey/LifeSync/actions/workflows/ci.yml)

A central login for several web apps, and later their mobile apps. Back-end services live in `src`.

| Folder | What it is |
|---|---|
| `src/LoginServer` | Accounts, profiles and OpenID Connect sign-in (ASP.NET Core Identity + OpenIddict) |
| `src/Recipes` | The recipe app: a .NET server, with pages written in React and TypeScript in its `web` folder |
| `src/Workouts` | The workout app, made in the same way. So far, people can plan a week from templates for their workout days, with sets, reps and weights, and log what they did |
| `src/Shared` | What the apps have in common: signing in, sending their pages and readable addresses. The React parts are in its `web` folder |
| `samples/SampleApp` | The smallest web app that signs in through the login server |
| `tests/LoginServer.Tests` | Unit tests, and integration tests that run the server in memory |
| `tests/Recipes.Tests` | The same for the recipe app's server |
| `tests/Workouts.Tests` | The same for the workout app's server |
| `tests/EndToEnd.Tests` | Real-browser tests across all the apps, using the installed Microsoft Edge |

To find where to change something, see the [project map](AGENTS.md). For why it is
built this way, see the [decisions](docs/decisions/README.md). For what is planned, see the
[roadmap](docs/roadmap.md).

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

Open https://localhost:7101 for the sample app, https://localhost:7201 for recipes, or https://localhost:7301 for
workouts. In development, emails (such as the confirmation link) are printed in the login server's terminal. Data survives restarts; `docker compose down --volumes` deletes it.

## Test it

    dotnet test --solution Platform.slnx
    npm test

The second command tests the React pages of every app in a simulated browser, using Vitest. It needs a build first.

Docker must be running for the first. Its tests start their own temporary PostgreSQL and never touch your development data.

When a change only touches one app, its own tests are enough. Rule 3 in [CLAUDE.md](CLAUDE.md) shows how to run them, and
which changes need every test.

Set `E2E_BROWSER=chrome` to use Chrome instead of Edge.

## Lint it

Every build checks the code against .NET's recommended rules and `.editorconfig`, and fails on any problem. To fix
formatting and most style problems automatically:

    dotnet format Platform.slnx

The rules also reject most dead code: unused private members, parameters, values and `using` lines, internal classes
that are never created, and unreachable code. They can't detect public or internal methods that nothing calls.

ESLint checks the React code, including mistakes that need type information, such as a request nobody waits for. Its
rules are in `eslint.config.js`. After a build:

    npm run lint

GitHub also checks every pull request for copied code. To run that check yourself:

    npx jscpd@5.4.4 .

It fails on any copied block of 75 or more tokens (words and symbols), which is roughly 10 to 15 lines. The limits
are in `.jscpd.json`.

## Try changes on a temporary copy

    node tests/temporary-apps.mjs

This runs the recipe app at https://localhost:7211, the workout app at https://localhost:7311, the sample app at
https://localhost:7111 and the login server at https://localhost:7011, with new, empty databases, next to your own copy.
It also creates an account to sign in with, and prints its email address and password.
Ctrl+C stops them and deletes the databases.
It needs Docker.

Claude uses it to check changes in a real browser once a day, following
`.claude/skills/browser-check/SKILL.md`.

## Page quality

GitHub runs [Lighthouse](https://github.com/GoogleChrome/lighthouse-ci) on every pull request. Accessibility or best
practices below 95 fails the check. Performance below 90 only warns, because GitHub's shared computers give uneven
scores. The pages and limits are in `lighthouserc.json`. To run it yourself (needs Chrome):

    node tests/temporary-apps.mjs npx @lhci/cli@0.18.0 autorun

## Load test

GitHub runs a [k6](https://k6.io) load test every Monday, or when you choose **Actions > Load test > Run workflow**. For
30 seconds, 20 people open the sign-in page over and over while 5 others keep signing in. It fails if more than 1% of
either goes wrong, or if 95% of requests aren't answered within 0.2 seconds (page) or 1.5 seconds (password). To run it
yourself, install k6, then:

    node tests/temporary-apps.mjs --for-load-tests k6 run tests/load/sign-in.js

## Code review

A separate Claude agent reviews each change before it is pushed. Rule 3 in [CLAUDE.md](CLAUDE.md) says how.

Claude also reviews every pull request when it is opened, and comments on the lines it questions. It can only read the
code and comment. It can miss problems, so a person still reads every change. Close and reopen the pull request to get
another review.

GitHub blocks merging until every comment on a line of code is resolved. Click **Resolve conversation** once the problem
is fixed, or if you disagree with it. Nothing blocks merging before the review has finished, so wait for the check named
**Claude reviews the changes**.

Reviews use the owner's Claude subscription, through a token that lasts a year. To replace it, run `claude setup-token`
and save the result on GitHub as the secret `CLAUDE_CODE_OAUTH_TOKEN`, under
**Settings > Secrets and variables > Actions**.

## Security checks

- **Code:** the build rejects unsafe Entity Framework SQL and broken cryptography. On GitHub,
  [CodeQL](https://codeql.github.com) also follows user input through the C# and TypeScript code to find
  SQL injection, command injection, unsafe file paths and cross-site scripting. Results are in the repository's
  **Security** tab.
- **Packages:** every build fails if a .NET package, direct or indirect, has a known vulnerability, and GitHub runs
  `npm audit` for the React ones. npm packages can't run their own code when they are installed.
  All checks also run every Monday, to catch newly announced ones.
- **Secrets:** GitHub runs [Gitleaks](https://github.com/gitleaks/gitleaks) over the full history. It runs after a push,
  when a secret is already public, so replace any secret it finds. Deleting it isn't enough.

## Add an app

Add an entry to `LoginServer:Clients`. Set its `SignInUrl` to the address in the app that starts signing in, so people
get back to the app after creating an account or resetting a password. Server-side web apps get a `ClientSecret`;
mobile apps set `Native: true`
and have none. Both use the authorization code flow with PKCE. Browser-only apps should sign in through their own
small server, as the sample does, so tokens never reach the page. An app in this repository gets that server from
`src/Shared`, as `src/Recipes/Program.cs` shows, and its layout, landing page and form fields from `src/Shared/web`, as
`src/Recipes/web/src/routes.tsx` shows.

Microservices validate access tokens with the keys published at `/.well-known/openid-configuration`. The tokens hold
only the user's ID (`sub`); the username (`preferred_username`), names and email come from `/connect/userinfo`. Before the first API service, define a
scope and audience for it so that a token for one service isn't accepted by another.

## Change the database

    dotnet tool restore
    dotnet ef migrations add <Name> --project src/LoginServer --output-dir Data/Migrations

For another app's database, use its folder, such as `--project src/Recipes`. Each app has its own database on the same PostgreSQL server.

Set `ASPNETCORE_ENVIRONMENT=Development` first. Development applies migrations at startup; elsewhere, apply them when deploying.

## Before production

The server refuses to start outside development without these settings. Keep secrets in environment variables or a
secret store, not in this repository.

- `ConnectionStrings:Login`, and `LoginServer:PublicUrl` (https)
- `LoginServer:DataProtectionKeysPath`: private, backed-up storage. Losing these keys locks out everyone who uses MFA.
- `LoginServer:SigningCertificate` and `EncryptionCertificate`: `Path` and `Password` of a PFX file
- `LoginServer:Smtp`: `Host`, `Port`, `From`, `UserName`, `Password`

Still to do:

- Connect to PostgreSQL over TLS (`SSL Mode=VerifyFull`), as a user with access to this database only.
- Behind a proxy, configure forwarded headers for that proxy only. Otherwise all users share one rate limit.
- Check new passwords against a list of breached ones.
- Limit how many recipes one person can save, and how quickly.

The recipe app needs `ConnectionStrings:Recipes`, and the workout app `ConnectionStrings:Workouts`. Both need
`Login:Authority` (the login server's address), `Login:ClientId` and `Login:ClientSecret`, and a matching entry in
`LoginServer:Clients`. ASP.NET Core's data protection keys must also survive restarts, or everyone is
signed out of the app each time it restarts.

## Known limits

- Signing out ends the central session and the app you signed out from. Other apps keep their own session until it expires.
- After a password change, access tokens already issued last up to 15 minutes. Other browsers are signed out within about a minute.
- An authenticator code can be used again while it is still valid.
- Users can't yet change their email address or username, or delete their account.
