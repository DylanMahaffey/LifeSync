# Needed along the way

- **Before storing height, weight, what someone eats, or anything else about their body or health:** the person agrees to
  terms that say what is stored, what for, and who can see it. Nothing of it is required, and people can delete it.
  Sharing it with a trainer needs its own consent.
- **Before the calendar shows workouts, and before the AI interface:** services that accept only tokens that are for them. The login server can
  give such tokens, and the workout app checks them. The calendar still has to be allowed to ask for them, and to do so. See
  [add an app](../reference/add-an-app.md#let-an-app-call-a-service).
- **Before public recipes and comments:** a way to report and remove content.
- **Before real users:** a way for people to delete their account and their data in every app. The terms and the privacy
  policy are reviewed, also by a lawyer, because some places have their own laws for health data.
- **Before running more than one copy of an app** behind a load balancer:
  - Share the keys that protect sign-in cookies between all copies, or people are signed out at random. The login server
    has a setting for where its keys are kept. The other apps need one too.
  - Count rate limits in one shared place. Each copy counts by itself now, so three copies allow three times the tries.
  - Keep waiting emails in a database. They are in memory now, so they are lost if that copy stops.
