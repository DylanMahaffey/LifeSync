# 3. Build the login server with OpenIddict and ASP.NET Core Identity

**Status:** in use since 22 December 2026

## Why

Identity handles accounts and passwords. OpenIddict handles the OpenID Connect protocol. Both are free and open source,
and they are made to work together. We write the pages and the rules, but not the cryptography or the protocol.

## Other options

- **Keycloak:** a complete, ready-made login server. Customizing it means working in Java, and it would be a second
  technology to run beside the .NET services.

## What it costs

- We are responsible for running it safely: updates, keys, backups and monitoring.
  [Production](../reference/production.md) lists what is needed before production.
- Features that a ready-made server includes, such as signing in with Google, have to be added.
