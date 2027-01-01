# Workouts

## First version

- **Templates** for workout days, such as "Push A". A template has a title and a list of movements, but no sets, reps or
  weights. People can make as many as they like. Movements are suggested from a list of 897, stretches included, and
  people can type their own.
- **Programs**, which work like a week calendar. Each day is a rest day or gets a template, which fills in the day's
  title and movements. The sets, the reps or time, and the weights are set in the program. A program has one week or
  more, and starts over after the last one until it is changed.
- **Copies:** a new template or program can start as a copy of another one.
- **Progression**, as suggestions at the end of a program, which people can turn off. The program then opens with a plus
  at the movements that reached their goal every time, and a minus at those that fell short on more than one day. Each
  movement is only compared with its own goal, so it fits every kind of program. What to change, and by how much, is up
  to the person.
- **Logging** what was really done, one set at a time, or all at once afterwards for people who don't want their phone
  out while they train. The program suggests, and the log is what counts: any movement can
  be swapped, skipped or added, and the whole day can be replaced. That doesn't change the program.
  While someone logs a session, the screen:
  - shows the planned reps and weight of the set they are on
  - lets them go on to the next movement early
  - lets them change the next movement before they get to it
  - lets them add more sets than planned
- **A goal**, for those who want one: lose weight, lose fat and build muscle, maintain their physique, or build muscle.
  They agree to what is stored first. The app then calculates calories and protein for a day, which they can change. See
  [decision 13](../decisions/0013-calories-and-protein.md).
- **Body weight**, for those who want it, on any day, with or without a goal. The start page asks for it until it is there
  for today, and compares this week's average with last week's, because single days differ. There are no streaks, warnings
  or judgments about it. People agree to what is stored first, and can delete all of it at once.
- **A dashboard** as the start page, for the current program:
  - Cards for the days around today, with today in the center. People start, log, view or correct a session there, and can
    open the whole week as a calendar.
  - Missed sessions: it asks about planned days without a log, up to two weeks back, until each one is filled in or
    skipped. People go through them one after the other with the plan already there, or skip them all. Someone's first
    program only counts from their first logged workout. The program keeps no older versions, so changing its
    days or its current week can make the app ask about past days that were never planned.
  - A day up to a week ahead can be changed for that date alone, to rest or to another template, and back. The program
    stays the same. The day gets the sets, reps and weights that the program has for that template. Setting other numbers
    for one date, or swapping two days in one step, isn't possible yet.
  - Progress on one movement, as a list with the best set of each time: the heaviest one, then the one with the most reps
    or the longest time. The start page shows the last two times of the first movement of the newest finished session. It
    only shows numbers, without judging them. A chart comes with the [styling](styling.md).
  - Body weight

It is built in this order, and the details of each step are settled when it starts:

1. Share the recipe app's server code that every app needs
2. Share its React code in the same way
3. An empty workout app that people can sign in to
4. Day templates, then the program for one week that they are used in. That week was the start page at first.
5. Sets, reps and weights in the program
6. Logging: first the workout that was planned, during it or afterwards. Then swapping and adding movements, doing
   another day or an empty workout, and seeing what was done last time. Using the app for real workouts then shows what
   the rest needs.
7. Several weeks in a program, then several programs to switch between
8. Progression, which needs logs to work from
9. A goal with calories and protein, then body weight
10. The dashboard: first the cards and the whole week, then missed sessions, then changing one date, and then progress on
    one movement

## Sessions, before deployment

More than one workout a day should be easy, and a workout doesn't have to be one in the gym. Now a program has one
template for each day, people follow one program at a time, and a template needs at least one movement.

- **"Session" instead of "day template"**, everywhere in the app. A day can have several, so a name for the whole day
  doesn't fit anymore.
- **Sessions without movements:** a title is enough, with a note for those who want one, such as "Bike riding" or "Jiu
  Jitsu class". This makes the app useful for sports and classes too, and for the [trainers and coaches](trainers.md)
  who teach them.
- **Several sessions a day, in two ways:**
  - In one program, by adding another session to a day
  - By following two programs at once, such as one for strength and one for running. Each keeps its own weeks.
- **A time of day** for each planned session: morning, afternoon, night, or not set. Not set is the default. Sessions
  with a time of day are shown in that order.
- **The exact time**, when logging, only for those who want to add it

To decide when it starts:

- How "session" stays clear when it means both what people make once, such as "Push A", and what they do on a date
- What logging looks like for a session without movements, and whether it can have a duration
- How the start page, missed sessions, changing one date and the suggestions after a program work with several sessions
  a day and two programs
- Whether two programs is the limit
- Where sessions without a time of day go in the order

It changes what is stored. The calendar already gets a list of sessions for each day, each with a title. New for it are
the time of day and the exact time, a way to tell planned sessions on the same date apart, and planned sessions that stay
when another one that day is logged. Doing it before deployment means that no real user's data has to be moved.

## Target

- More to fill in for those who want it, with or without a trainer:
  - A short check-in each week: sleep, soreness, stress, energy and pain. Simple rules, and not AI, can then suggest a
    change, such as more rest.
  - The effort of a set: how many more reps would have been possible
  - Once: goal, experience, available days, equipment, injuries and a standard health screening
  - Waist size
- Trainers with clients, in an app of their own. See [Trainers app](trainers.md).
- Count the week's sets for each muscle
- Rename or remove a movement of your own
- Something of its own for stretches
- Adjust the calories of a goal to how the weight really changes
- Log without an internet connection
