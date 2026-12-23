# Roadmap

What LifeSync is meant to become, and what is being built now. Work goes one piece at a time: when an app's first
version is done, we choose between its next version and another app.

**Now:** the first version of the recipe app. The landing page, signing in and an empty dashboard are built. Adding,
editing and deleting recipes comes next.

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
- Add, edit and delete recipes
- Put a recipe on a date, so that the calendar has something to show

**Target**

- Private or public recipes
- Public recipes can be viewed without signing in
- Other users can search public recipes, like or dislike them, and comment on them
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
