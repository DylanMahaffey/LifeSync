# Roadmap

What LifeSync is meant to become, and what is being built now. Work goes one piece at a time, in the order below.

What the three apps do comes first, and how they look comes after that. Only the trainer meal plans come later.
Until then, the automatic accessibility tests and the WCAG guidelines are enough. See [Styling](#styling).

**Now:** the first version of the [workout app](#workouts). People can sign in, make day templates,
plan one week or more that repeat, with sets, reps and weights, and log their workouts, also when they do something
else than planned. They can keep several programs and switch between them. After the last week of a program, their logs
say which movements are ready for more, and which need less. They can set a goal, which gives them calories and
protein, and log their weight. The start page shows the days around today as cards, and asks about missed sessions. The
rest of the dashboard comes next: changing one date without changing the program. The recipe app is built, apart from the
meal plan for the week and logging what was eaten.

**The order:**

1. Workouts: plan programs, log workouts and see progress
2. Calendar: a weekly planner that shows the workouts, and later the meals
3. Meal plan for the week, in the recipe app and then in the weekly planner. Then logging what was really eaten, with its
   calories and protein.
4. [Trainers](#trainers-and-creators), in the workout app, free at first. This starts with the shared place that knows who
   trains whom, and includes a view of each client's week.
5. [Styling](#styling): how all three apps look, and a closer look at accessibility
6. [Trainer meal plans](#trainers-and-creators), also free at first: trainers send meal plans to their clients, and review
   the past week with them. This is the last step before deployment.
7. [Deployment](#deployment): the apps go online for real users
8. Public recipes, with a way to report and remove them
9. [Creators](#trainers-and-creators), in the recipe app, also free at first
10. [AI interface](#ai-interface): for recipes and workouts. It needs the public address that deployment gives it.
11. Charging for some of it, once enough people use the apps

| App | Status |
|---|---|
| Login server | Built |
| Recipes | Built, apart from the meal plan for the week and logging what was eaten, which may go into the workout app |
| Workouts | Being built |
| Calendar | Not started. It comes after the first version of workouts. |
| AI interface | Not started. It comes after deployment. |

## Recipes

**First version**

- A landing page that asks people to sign in
- A dashboard for people who are signed in
- Add, edit and delete recipes. Each one can have tags, such as "Baking" or "Italian". Common ones are suggested, and
  people can make up their own.
- Search your own recipes by title, one ingredient and tags
- Scale a recipe to a number of people, or to the amount you have of one ingredient. The number of servings is
  optional, and a recipe without it, or without any exact amounts, can't be scaled.
- The calories, protein, carbs and fat of one serving, for those who want them. They are typed in, or calculated from the
  ingredients with imported food data. That needs a weight for every ingredient that isn't optional.
- Link an ingredient to another of your own recipes, such as a pizza dough. A recipe can't use itself, also not through
  other recipes. Calculated macros count it by servings instead of by weight, and follow changes to the other recipe.
- Plan the week's meals, so that the calendar can show them. This comes after the first version of the calendar.
- Log what was really eaten, also when eating out, with its calories and protein. A planned meal should take one press.
  Trainers need this to see a client's week. Whether it belongs in this app or the workout app is decided when it starts.

**Target**

- Private or public recipes
- Public recipes can be viewed without signing in
- Other users can search public recipes in the same ways, like or dislike them, and comment on them
- Creators that people can follow, and later subscribe to. See [Trainers and creators](#trainers-and-creators).
- Shopping lists that leave out what is already in the pantry
- Suggestions on whether the planned meals fit the goal set in the workout app

## Workouts

**First version**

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
  [decision 13](decisions/0013-calories-and-protein.md).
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
  - A day that is still to come can be changed for that date alone. The program stays the same.
  - Progress on one movement, as a list with the best set of each time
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

**Target**

- More to fill in for those who want it, with or without a trainer:
  - A short check-in each week: sleep, soreness, stress, energy and pain. Simple rules, and not AI, can then suggest a
    change, such as more rest.
  - The effort of a set: how many more reps would have been possible
  - Once: goal, experience, available days, equipment, injuries and a standard health screening
  - Waist size
- Trainers with clients. See [Trainers and creators](#trainers-and-creators).
- Count the week's sets for each muscle
- Rename or remove a movement of your own
- Something of its own for stretches
- Adjust the calories of a goal to how the weight really changes
- Log without an internet connection

## AI interface

Lets people use the apps through their own AI. For example, someone asks their AI to read a recipe from a video and add
it to the recipe app. LifeSync itself contains no AI.

- Each app has its own interface to its own data, with the same rules as its pages
- People connect their AI by signing in through the login server
- It needs a public address before an AI that runs elsewhere can reach it, so that part waits until the apps are deployed

## Calendar

**First version**

- A weekly planner with the program from the workout app. The meals follow when the recipe app can plan them.
- Sync with a Google or Apple calendar. These two connect in different ways, so each is a separate step.

**Target**

- Events, upcoming activities, bills that are due, and custom entries
- Calendars shared with other people

## Trainers and creators

Nobody pays for these features at first, so that they bring people in. The trainer features are ready at the first
deployment. Trainers who join before charging starts give feedback and help decide what is built. In return, they are
grandfathered in: the trainer features stay free for them forever. Each part needs its own plan first, and people never
lose their own recipes, programs or logs.

**Trainers, in the workout app**

- Trainers who join after charging starts will pay, and clients never do
- Clients accept an invitation, see what their trainer can see, and can stop sharing at any time
- Trainers build programs for their clients
- Trainers see a client's week on one page: the workouts that were logged and the meals that were eaten, each compared with
  the client's own plan, and the calories and protein of each day compared with the client's goal. They only see what the
  client shares.

**Trainer meal plans**, the last step before deployment

- Trainers send a client a meal plan for a week. It can have a snack allowance: any food, up to a number of calories.
- Trainers review a client's past week. The page with the client's week then also shows, for each day, the meals of the plan
  they sent next to what the client logged, and they can leave a comment about the week.

**Creators, in the recipe app**

- People can follow a creator. With enough followers, a creator can offer a subscription. How many is still open.
- Subscribers can open all of the creator's recipes, also new ones, for as long as they subscribe
- LifeSync could keep a share of each subscription

**Needed first**

- For trainers: the meal plan, logging what was eaten, and one shared place that knows who trains whom and who joined
  early, because more than one app needs it
- For creators: public recipes
- For charging: a payment service that can also pay creators

## Styling

Starts when all three apps do what their first versions should, and the trainer features work, apart from the trainer meal
plans. Those come after it, so their pages get the same styling and the same checks when they are built. This is also when
accessibility gets a closer look:

- Every page with text enlarged to 200%
- Every page with a real screen reader

## Deployment

The first deployment should be ready for serious use, and cost as little as possible until there is income. These are
decided together when it starts:

- Where the apps, their databases and their backups run
- How a change gets from a pull request to the real apps, and back again when something is wrong
- Which branches there are

## Needed along the way

- **Before storing height, weight, what someone eats, or anything else about their body or health:** the person agrees to
  terms that say what is stored, what for, and who can see it. Nothing of it is required, and people can delete it.
  Sharing it with a trainer needs its own consent.
- **Before the AI interface and the calendar:** tokens that work for only one service. See
  [decision 5](decisions/0005-short-lived-tokens.md).
- **Before public recipes and comments:** a way to report and remove content.
- **Before real users:** a way for people to delete their account and their data in every app. The terms and the privacy
  policy are reviewed, also by a lawyer, because some places have their own laws for health data.
- **Before running more than one copy of an app** behind a load balancer:
  - Share the keys that protect sign-in cookies between all copies, or people are signed out at random. The login server
    has a setting for where its keys are kept. The other apps need one too.
  - Count rate limits in one shared place. Each copy counts by itself now, so three copies allow three times the tries.
  - Keep waiting emails in a database. They are in memory now, so they are lost if that copy stops.
