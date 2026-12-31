# Add an app: connect it to the login server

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

Give a new app in this repository its own `CONTEXT.md`, and a row in [AGENTS.md](../../AGENTS.md).
