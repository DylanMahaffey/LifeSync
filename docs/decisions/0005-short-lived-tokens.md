# 5. Issue short-lived tokens that hold only the user's ID

**Status:** in use since 22 December 2026

## Why

An app sends an access token to a service to show who is asking. Services check the token's signature with the login
server's public key, without calling the login server each time. That is fast, but it means a stolen token works until it
expires. So access tokens last 15 minutes, and apps get new ones with a refresh token, which lasts 14 days and can be
cancelled.

Access tokens are signed but not encrypted, so anyone holding one can read it. That is why they hold only the user's ID.
Names and email addresses come from the login server's `userinfo` address instead.

Each access token is for one recipient, which it names in `aud`. Signing in gives a token for the login server, to ask for
the person's name and email address. To call another service, an app asks for a token for that service alone, which can't be
used to read them. So a service can't use a token that it receives on another service.

## Other options

- **Encrypted tokens:** every service would need a secret key to read them, and each copy of that key could leak.
- **Asking the login server about every request:** tokens could be cancelled at once, but every service would depend on
  the login server for every request.
- **One token for every service that an app uses:** simpler for the app, but each of those services could use it on the
  others.

## What it costs

- After a password change, access tokens already issued work for up to 15 minutes.
- An app that calls two services needs a token for each.
- Each service has to check that a token is for it. The workout app is the first that does, in
  [ServiceTokens.cs](../../src/Workouts/ServiceTokens.cs).
