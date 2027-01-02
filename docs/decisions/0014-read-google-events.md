# 14. Only read events from Google, and store none of them

**Status:** in use since 1 January 2027. People choose which of their calendars show.

## Why

People want to see their appointments next to their workouts. Events say a lot about someone, so the calendar asks for as
little as it can, and keeps as little as it can:

- **Only reading:** Google is asked for the right to view events and the list of calendars, and for nothing else. A mistake in LifeSync can't change
  someone's Google calendar.
- **No stored events:** they are asked for each time that a week is opened.
- **Encrypted access:** the calendar's database holds Google's refresh token for each person who connects. ASP.NET Core's
  data protection encrypts it, so a copy of the database alone gives nobody access.
- **Only the main calendar at first:** people choose the others themselves. The database holds the IDs of the chosen ones,
  not encrypted. An ID can be the email address of someone who shares their calendar. The names stay at Google.
- **On the server:** the token isn't in the sign-in cookie, as the login server's tokens are. So it can be deleted when
  someone disconnects, and it is the same on all their devices.

Signing in to LifeSync stays apart from this. Connecting Google never decides who someone is, and the person who comes back
from Google has to be the one who began.

ASP.NET Core can connect to any service that uses OAuth, so this needs no package from Google.

## Other options

- **Also writing workouts to Google:** people would see them on their phone, but workouts have no time of day yet. It may
  come after [sessions](../roadmap/workouts.md#sessions-before-deployment), and needs a right of its own.
- **Storing the events:** faster, and it works while Google doesn't answer. But it is much more private data to protect, and
  to keep the same as in Google.
- **The secret address of a Google calendar:** no review by Google, but people have to find and copy it, and anyone who gets
  it can read everything.

## What it costs

- The calendar needs a database, and its data protection keys have to be kept. Without the keys, people have to connect again.
- Events come a moment after the week itself, and not at all while Google has a problem. Each week takes one request to
  Google for a token, and one for each calendar that shows. So at most 20 can show.
- People have to allow both rights, or they aren't connected.
- Google has to review the app before everyone can connect.
