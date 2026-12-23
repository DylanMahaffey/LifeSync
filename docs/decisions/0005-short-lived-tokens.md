# 5. Issue short-lived tokens that hold only the user's ID

**Status:** in use since 22 December 2026

## Why

An app sends an access token to a service to show who is asking. Services check the token's signature with the login
server's public key, without calling the login server each time. That is fast, but it means a stolen token works until it
expires. So access tokens last 15 minutes, and apps get new ones with a refresh token, which lasts 14 days and can be
cancelled.

Access tokens are signed but not encrypted, so anyone holding one can read it. That is why they hold only the user's ID.
Names and email addresses come from the login server's `userinfo` address instead.

## Other options

- **Encrypted tokens:** every service would need a secret key to read them, and each copy of that key could leak.
- **Asking the login server about every request:** tokens could be cancelled at once, but every service would depend on
  the login server for every request.

## What it costs

- After a password change, access tokens already issued work for up to 15 minutes.
- Tokens don't yet say which service they are for. Before the first back-end service, that must be added, so that a
  token for one service isn't accepted by another.
