# 2. Use one central login, through OpenID Connect

**Status:** in use since 22 December 2026

## Why

Several apps are planned, first on the web and later on phones. With one login, a person has one account and one
password, and signs in once. The sensitive code is in one place, where it can be tested and fixed once.

OpenID Connect is the standard way for apps to do this, so each app can use a well-tested library instead of our own
invention. Apps use the authorization code flow with PKCE, which suits both web and mobile apps. Weaker flows are
refused.

The login server keeps only a basic profile. Each app keeps its own data in its own service.

## Other options

- **Separate accounts in each app:** simpler for the first app, but people would need an account for each one, and the
  security work would be repeated.

## What it costs

- If the login server is down, nobody can sign in to any app.
- Signing out ends the central session and the current app's session. Other apps stay signed in until their own session
  ends.
