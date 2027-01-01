# Add an app: connect it to the login server

Add an entry to `LoginServer:Clients`. Set its `SignInUrl` to the address in the app that starts signing in, so people
get back to the app after creating an account or resetting a password. Server-side web apps get a `ClientSecret`;
mobile apps set `Native: true`
and have none. Both use the authorization code flow with PKCE. Browser-only apps should sign in through their own
small server, as the sample does, so tokens never reach the page. An app in this repository gets that server from
`src/Shared`, as `src/Recipes/Program.cs` shows, and its layout, landing page and form fields from `src/Shared/web`, as
`src/Recipes/web/src/routes.tsx` shows.

Microservices validate access tokens with the keys published at `/.well-known/openid-configuration`. The tokens hold
only the user's ID (`sub`). An app gets the username (`preferred_username`), names and email from `/connect/userinfo`,
with the token from signing in. With a token for a service, that address gives only the ID.

Give a new app in this repository its own `CONTEXT.md`, and a row in [AGENTS.md](../../AGENTS.md).

## Let an app call a service

Each access token is for one recipient: the login server, or one service. See
[decision 5](../decisions/0005-short-lived-tokens.md).

1. Add the service to `LoginServer:Services`, with a name that ends in `-api`, such as `workouts-api`. Add it to
   `Services` of each app in `LoginServer:Clients` that may call it.
2. The app asks for the scopes `offline_access` and `workouts-api` when someone signs in. The access token that it gets
   then is for the login server only.
3. To call the service, the app refreshes with `scope=workouts-api` and nothing else. It keeps the new refresh token, and
   can use it to ask for another service. When two tabs refresh at the same moment, one can be refused, so it tries again.
   The calendar does this in [ServiceTokens.cs](../../src/Calendar/ServiceTokens.cs).
4. The service accepts a token only if all of these are right: the signature, the issuer, the expiry time, the type
   (`at+jwt`), and its own name as both the audience (`aud`) and the scope. The workout app does this in
   [ServiceTokens.cs](../../src/Workouts/ServiceTokens.cs). Move that to `src/Shared` when a second app needs it.
