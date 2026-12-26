# Roadmap

What LifeSync is meant to become, and what is being built now. Work goes one piece at a time, in the order below.

What the three apps do comes first, and how they look comes after that. Until then, the automatic accessibility tests
and the WCAG guidelines are enough. See [Styling](#styling).

**Now:** planning the first version of the workout app. None of it is built yet. The recipe app is built, apart from the
meal plan for the week.

**The order:**

1. Workouts: build workouts
2. [AI interface](#ai-interface): for recipes and workouts
3. Weekly plans: meals in the recipe app, and workouts in the workout app
4. Calendar: a weekly planner that shows both plans

| App | Status |
|---|---|
| Login server | Built |
| Recipes | Built, apart from the meal plan for the week |
| Workouts | Being planned |
| AI interface | Not started. It comes after building workouts. |
| Calendar | On hold. It needs the weekly plans first, and planning workouts may bring new ideas for it. |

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

- Build workouts
- Plan the week's workouts, so that the calendar has something to show. This comes after the AI interface.

**Target**

- Plan the sets and reps for each exercise
- Log the sets and reps actually done
- Log the week's fatigue and get a suggested change, from simple rules and not AI
- Track body weight and BMI
- Set a goal: lose weight, maintain physique or gain muscle

## AI interface

Lets people use the apps through their own AI. For example, someone asks their AI to read a recipe from a video and add
it to the recipe app. LifeSync itself contains no AI.

- Each app has its own interface to its own data, with the same rules as its pages
- People connect their AI by signing in through the login server
- It needs a public address before an AI that runs elsewhere can reach it, so that part waits until the apps are deployed

## Calendar

**First version**

- A weekly planner with the meals planned in the recipe app and the workouts planned in the workout app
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
    has a setting for where its keys are kept. The recipe app needs one too.
  - Count rate limits in one shared place. Each copy counts by itself now, so three copies allow three times the tries.
  - Keep waiting emails in a database. They are in memory now, so they are lost if that copy stops.
