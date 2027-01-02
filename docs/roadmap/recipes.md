# Recipes

## First version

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
- Plan the week's meals, so that the calendar can show them, in four parts:
  1. People plan this week and next week, and nothing further ahead for now. A meal is one of their recipes or anything
     they type. There are no fixed meals such as breakfast: a time is optional, and a day shows the meals with a time
     first, then the others in the order they were added. The start page asks for a plan when this week has none, and for
     next week's from Friday on, or on a Sunday when this week has none. This is built.
  2. Less typing: copy a week's meals, and add a recipe to the plan from its page
  3. The recipe app answers other apps, and accepts only tokens that are for it
  4. The [calendar](calendar.md) shows the meals next to the workouts
- Log what was really eaten, also when eating out, with its calories and protein. A planned meal should take one press.
  People use this on their own and can look back at it later. The [trainers app](trainers.md) can show it to a trainer
  later, if the person shares it. It comes after the meal plan and before deployment. Whether it belongs in this app or
  the workout app is decided when it starts.

## Target

- Private or public recipes
- Public recipes can be viewed without signing in
- Other users can search public recipes in the same ways, like or dislike them, and comment on them
- An idea, not decided: search public recipes by meaning, so that "cozy winter dinner" finds a stew, and show similar
  recipes. Start with PostgreSQL's own text search, and only add this (with its `pgvector` extension) if real searches
  come up short. It needs an AI model that turns text into vectors, so first decide whether that fits the rule that
  [LifeSync itself contains no AI](ai-interface.md).
- Creators that people can follow, and later subscribe to. See [Creators](creators.md).
- Shopping lists that leave out what is already in the pantry
- Suggestions on whether the planned meals fit the goal set in the workout app
