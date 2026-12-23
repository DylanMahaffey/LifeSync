# 6. Keep every app in one repository, but run each one separately

**Status:** in use since 23 December 2026

## Why

The login server and each app are separate programs with their own databases, so one app can stop without stopping the
others. Where the code is stored doesn't change that, so it was chosen for how we work:

- A change to the login server and an app can go in one pull request, and the browser tests check them together.
- There is one set of rules, security scans and tests to look after.
- One link shows the whole system.

These rules keep the apps independent, so that one can still move to its own repository later:

- An app never reads another app's database.
- Apps talk to each other only over the web, never by calling each other's code.
- Each app can be started, updated and stopped on its own.

## Other options

- **A repository for each app:** useful when separate teams own the apps, or when some code must be private. For one
  small team it means repeating the setup, and a change to two apps needs two pull requests that match.
- **One program that does everything:** simpler to run, but a fault in one app could stop them all.

## What it costs

- Every pull request runs every test, which gets slower as apps are added.
- The apps still share the login server. While it is down, nobody can newly sign in.
- During development they also share one PostgreSQL server, with a separate database for each app.
