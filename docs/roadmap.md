# Roadmap

What LifeSync is meant to become, and what is being built now. Work goes one piece at a time, in the order below.

What the three apps do comes first, and how they look comes after that. Until then, the automatic accessibility tests
and the WCAG guidelines are enough. See [Styling](#styling).

**Now:** the first version of the [workout app](#workouts). People can sign in, make day templates,
plan one week or more that repeat, with sets, reps and weights, and log their workouts, also when they do something
else than planned. They can keep several programs and switch between them. After the last week of a program, their logs
say which movements are ready for more, and which need less. The recipe app is built, apart from the meal plan
for the week.

**The order:**

1. Workouts: plan programs, log workouts and see progress
2. [AI interface](#ai-interface): for recipes and workouts
3. Meal plan for the week, in the recipe app
4. Calendar: a weekly planner that shows the meals and the workouts

| App | Status |
|---|---|
| Login server | Built |
| Recipes | Built, apart from the meal plan for the week |
| Workouts | Being built |
| AI interface | Not started. It comes after the first version of workouts. |
| Calendar | On hold. It needs the meal plan and the workout programs first, and building those may bring new ideas for it. |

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
- Plan the week's meals, so that the calendar has something to show. This comes after the AI interface.

**Target**

- Private or public recipes
- Public recipes can be viewed without signing in
- Other users can search public recipes in the same ways, like or dislike them, and comment on them
- Shopping lists that leave out what is already in the pantry
- Suggestions on whether the planned meals fit the goal set in the workout app
- Days of eating out and what was eaten, to track the week's calories. This might fit the workout app better.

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
- **A dashboard** with today's workout, this week, progress on one movement, and recent workouts

It is built in this order, and the details of each step are settled when it starts:

1. Share the recipe app's server code that every app needs
2. Share its React code in the same way
3. An empty workout app that people can sign in to
4. Day templates, then the program for one week that they are used in. That week is the start page, with today marked.
5. Sets, reps and weights in the program
6. Logging: first the workout that was planned, during it or afterwards. Then swapping and adding movements, doing
   another day or an empty workout, and seeing what was done last time. Using the app for real workouts then shows what
   the rest needs.
7. Several weeks in a program, then several programs to switch between
8. Progression, which needs logs to work from
9. The dashboard

**Target**

- Log the week's fatigue and get a suggested change, from simple rules and not AI
- Count the week's sets for each muscle
- Rename or remove a movement of your own
- Something of its own for stretches
- Track body weight and BMI
- Set a goal: lose weight, maintain physique or gain muscle
- Log without an internet connection

## AI interface

Lets people use the apps through their own AI. For example, someone asks their AI to read a recipe from a video and add
it to the recipe app. LifeSync itself contains no AI.

- Each app has its own interface to its own data, with the same rules as its pages
- People connect their AI by signing in through the login server
- It needs a public address before an AI that runs elsewhere can reach it, so that part waits until the apps are deployed

## Calendar

**First version**

- A weekly planner with the meals planned in the recipe app and the program from the workout app
- Sync with a Google or Apple calendar. These two connect in different ways, so each is a separate step.

**Target**

- Events, upcoming activities, bills that are due, and custom entries
- Calendars shared with other people

## Styling

Starts when all three apps do what their first versions should. This is also when accessibility gets a closer look:

- Every page with text enlarged to 200%
- Every page with a real screen reader

## Needed along the way

- **Before the AI interface and the calendar:** tokens that work for only one service. See
  [decision 5](decisions/0005-short-lived-tokens.md).
- **Before public recipes and comments:** a way to report and remove content.
- **Before real users:** a way for people to delete their account and their data in every app.
- **Before running more than one copy of an app** behind a load balancer:
  - Share the keys that protect sign-in cookies between all copies, or people are signed out at random. The login server
    has a setting for where its keys are kept. The other apps need one too.
  - Count rate limits in one shared place. Each copy counts by itself now, so three copies allow three times the tries.
  - Keep waiting emails in a database. They are in memory now, so they are lost if that copy stops.
