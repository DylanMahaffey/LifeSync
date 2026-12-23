# 4. Store data in PostgreSQL

**Status:** in use since 22 December 2026. It replaced SQLite, which was used for the first version only.

## Why

SQLite needed no setup, which was useful for getting started. It keeps everything in one local file, which doesn't suit
a login server that many apps depend on. We moved before building other services, so that they wouldn't copy a temporary
setup.

PostgreSQL is free, open source and offered by the major hosting providers. Development, tests and production all use
it, so a problem that only appears on the real database shows up in the tests.

## Other options

- **Staying on SQLite until launch:** less to install, but the tests would check a different database from the real one.

## What it costs

- Docker must be running to develop or test.
- Each service should have its own database, so there will be more of them to back up and upgrade.
