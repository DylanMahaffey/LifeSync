# Calendar

## First version

In this order:

1. An app that people can sign in to, with a week. This is built.
2. The week shows the workouts from the workout app, with links to them. This is built.
3. People can look at the weeks before and after this one. This is built.
4. Sync with a Google calendar. This is built. It came before the workout app's
   [sessions](workouts.md#sessions-before-deployment), so anything that it does with workouts has to be ready for several
   a day: a date alone must not be what identifies a planned workout. Until then, a workout has a date and no time. A time
   of day or an exact time is added later.

   Events only go from Google to LifeSync, in three parts:
   - People can connect Google Calendar, and disconnect it. This is built.
   - The week shows the events of their Google Calendar. This is built.
   - People choose which of their Google calendars show, also those that others share with them. This is built.

   Whether workouts also go to Google is decided after the workout app's sessions. See
   [decision 14](../decisions/0014-read-google-events.md).
5. The week shows the meals too. The recipe app has to be able to plan them first, so this is part of the meal plan.

For now, the calendar is finished with what the other apps know and Google Calendar.

When the workout app gets [several sessions a day](workouts.md#sessions-before-deployment), the week shows them in the
order of the day, with their time of day.

## Apple calendar: postponed

Syncing with an Apple calendar waits until the owner of LifeSync decides to bring it in. No other step waits for it. On
1 January 2027, these were the ways for a web app to read one:

- **Apple's own screen to allow an app:** the closest to how Google works. [Apple describes it](https://support.apple.com/121539)
  for "supported" apps only, and doesn't say there how an app becomes one. Developers seem to have to ask Apple for it.
  Whether it can be limited to reading isn't known.
- **An [app-specific password](https://support.apple.com/en-gb/HT6186):** people make one at Apple and type it into
  LifeSync, which has to store it. It is probably not limited to reading, or to the calendar.
- **The link of a public calendar:** only for reading, but anyone who has the link can see the calendar.

[Decision 14](../decisions/0014-read-google-events.md) asks for as little access as possible, and only the first way could
fit it. Look all of this up again before planning the sync.

## Target

- Events, upcoming activities, bills that are due, and custom entries
- Calendars shared with other people
