# Google Calendar: let a copy of the calendar connect to it

The calendar runs without this, and then says that connecting isn't set up. The client secret is a password: never put it
in this repository. Why it works as it does is in [decision 14](../decisions/0014-read-google-events.md).

## On your computer

1. In the [Google Cloud console](https://console.cloud.google.com), make a project and enable the Google Calendar API.
2. Under Google Auth Platform, fill in the app's name and your email address. Choose "External" as the audience, and add your
   own Google account as a test user.
3. Under Data Access, add these two scopes, and no other:

       https://www.googleapis.com/auth/calendar.events.readonly
       https://www.googleapis.com/auth/calendar.calendarlist.readonly

4. Under Clients, make a client of the type "Web application", with this redirect address:
   `https://localhost:7401/google/callback`.
5. Store its ID and secret outside the repository. In PowerShell, each of these asks for the value, so that it doesn't stay
   in the history of your commands:

       dotnet user-secrets set "Google:ClientId" (Read-Host "Client ID") --project src/Calendar
       dotnet user-secrets set "Google:ClientSecret" (Read-Host "Client secret") --project src/Calendar

6. Start the calendar again, and open https://localhost:7401/google.

While the project is in testing, only its test users can connect, and
[their access ends after 7 days](https://support.google.com/cloud/answer/15549945). The week then asks
them to connect again.

## In production

Use a separate Google project, with the real address of the calendar, and the [settings](production.md). Google has to
[review the app](../roadmap/deployment.md) before everyone can connect.
