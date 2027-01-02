# Calendar

## First version

In this order:

1. An app that people can sign in to, with a week. This is built.
2. The week shows the workouts from the workout app, with links to them. This is built.
3. People can look at the weeks before and after this one. This is built.
4. Sync with a Google calendar, and then with an Apple calendar. These two connect in different ways, so each is a
   separate step. They come before the workout app's [sessions](workouts.md#sessions-before-deployment), so anything that
   they do with workouts has to be ready for several a day: a date alone must not be what identifies a planned workout.
   Until then, a workout has a date and no time. A time of day or an exact time is added later.

   For Google, events only go from Google to LifeSync, in three parts:
   - People can connect Google Calendar, and disconnect it. This is built.
   - The week shows the events of their Google Calendar. This is built.
   - People choose which of their Google calendars show, also those that others share with them. This is built.

   Whether workouts also go to Google is decided after the workout app's sessions. See
   [decision 14](../decisions/0014-read-google-events.md).
5. The week shows the meals too. The recipe app has to be able to plan them first, so this is part of the meal plan.

For now, the calendar is finished with what the other apps know and these two syncs.

When the workout app gets [several sessions a day](workouts.md#sessions-before-deployment), the week shows them in the
order of the day, with their time of day.

## Target

- Events, upcoming activities, bills that are due, and custom entries
- Calendars shared with other people
