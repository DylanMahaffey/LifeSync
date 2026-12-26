# Roadmap

What LifeSync is meant to become, and what is being built now. Work goes one piece at a time: when an app's first
version is done, we choose between its next version and another app.

**Now:** the first version of the recipe app. The landing page, signing in, and adding, viewing, editing,
deleting, searching and scaling recipes are built. Putting them on a date comes next.

| App | Status |
|---|---|
| Login server | Built |
| Recipes | In progress |
| Workouts | Not started |
| Calendar | Not started. It needs recipes and workouts first. |

## Recipes

**First version**

- A landing page that asks people to sign in
- A dashboard for people who are signed in
- Add, edit and delete recipes. Each one says whether it is sweet or savory, whether it is cooked or baked, and
  optionally its cuisine.
- Search your own recipes by title, one ingredient, sweet or savory, cooking or baking, and cuisine
- Scale a recipe to a number of people, or to the amount you have of one ingredient. The number of servings is
  optional, and a recipe without it, or without any exact amounts, can't be scaled.
- Put a recipe on a date, so that the calendar has something to show

**Target**

- Private or public recipes
- Public recipes can be viewed without signing in
- Other users can search public recipes in the same ways, like or dislike them, and comment on them
- Ingredients that link to another recipe, such as a sauce
- Meal plans for the week
- Shopping lists that leave out what is already in the pantry
- Calories, protein and other macronutrients for each recipe
- Suggestions on whether the planned meals fit the goal set in the workout app
- Days of eating out and what was eaten, to track the week's calories. This might fit the workout app better.

## Workouts

**First version**

- Build workouts
- Put a workout on a date, so that the calendar has something to show

**Target**

- Plan the sets and reps for each exercise
- Log the sets and reps actually done
- Log the week's fatigue and get a suggested change, from simple rules and not AI
- Track body weight and BMI
- Set a goal: lose weight, maintain physique or gain muscle

## Calendar

**First version**

- Show a month with the meals planned in the recipe app and the workouts planned in the workout app

**Target**

- Events, upcoming activities, bills that are due, and custom entries
- Calendars shared with other people

## Needed along the way

- **Before the calendar:** tokens that work for only one service. See
  [decision 5](decisions/0005-short-lived-tokens.md).
- **Before public recipes and comments:** a way to report and remove content.
- **Before real users:** a way for people to delete their account and their data in every app.
- **Before running more than one copy of an app** behind a load balancer:
  - Share the keys that protect sign-in cookies between all copies, or people are signed out at random. The login server
    has a setting for where its keys are kept. The recipe app needs one too.
  - Count rate limits in one shared place. Each copy counts by itself now, so three copies allow three times the tries.
  - Keep waiting emails in a database. They are in memory now, so they are lost if that copy stops.
