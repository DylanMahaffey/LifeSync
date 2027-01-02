# Production: what is needed before real users, and known limits

## Before production

The login server refuses to start outside development without these settings. Keep secrets in environment variables or a
secret store, not in this repository.

- `ConnectionStrings:Login`, and `LoginServer:PublicUrl` (https)
- `LoginServer:DataProtectionKeysPath`: private, backed-up storage. Losing these keys locks out everyone who uses MFA.
- `LoginServer:SigningCertificate` and `EncryptionCertificate`: `Path` and `Password` of a PFX file
- `LoginServer:Smtp`: `Host`, `Port`, `From`, `UserName`, `Password`

Still to do:

- Connect to PostgreSQL over TLS (`SSL Mode=VerifyFull`), as a user with access to this database only.
- Behind a proxy, configure forwarded headers for that proxy only. Otherwise all users share one rate limit.
- Check new passwords against a list of breached ones.
- Limit how many recipes and meals one person can save, and how quickly.

The recipe app needs `ConnectionStrings:Recipes`, and the workout app `ConnectionStrings:Workouts`. The
calendar needs `ConnectionStrings:Calendar`, and `Calendar:DataProtectionKeysPath`: private, backed-up storage. Losing these
keys means that everyone has to connect Google again. All three need `Login:Authority` (the login server's address), `Login:ClientId` and `Login:ClientSecret`, and a matching entry in
`LoginServer:Clients`. Services that apps call are listed in `LoginServer:Services`, see
[add an app](add-an-app.md#let-an-app-call-a-service). The calendar calls `workouts-api`, and needs `Workouts:Url`, the
workout app's address. With `Google:ClientId` and `Google:ClientSecret`, people can
[connect Google Calendar](google-calendar.md). ASP.NET Core's data protection keys must also survive restarts,
or everyone is signed out of the app each time it restarts.

## Known limits

- Signing out ends the central session and the app you signed out from. Other apps keep their own session until it expires.
- Signing out of the calendar while another tab is getting a new token can sign that browser in again. Keeping the tokens on
  the server, and not in the cookie, would prevent it.
- Only opening the week keeps someone signed in to the calendar. Without that, they have to sign in again after 14 days, even
  when they use its Google page.
- After a password change, access tokens already issued last up to 15 minutes. Other browsers are signed out within about a minute.
- An authenticator code can be used again while it is still valid.
- Users can't yet change their email address or username, or delete their account.
