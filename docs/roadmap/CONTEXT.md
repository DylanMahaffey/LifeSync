# Roadmap

What LifeSync is meant to become, and what is being built now. Work goes one piece at a time, in the order below.
Each app or topic has a page of its own. Read only the one that you work on, and
[Needed along the way](needed-along-the-way.md), which says what has to be ready before some of the steps.

What the three apps do comes first, and how they look comes after that. Only the trainer meal plans come later.
Until then, the automatic accessibility tests and the WCAG guidelines are enough. See [Styling](styling.md).

**Now:** the first version of the [workout app](workouts.md) is built. People can sign in, make day templates,
plan one week or more that repeat, with sets, reps and weights, and log their workouts, also when they do something
else than planned. They can keep several programs and switch between them. After the last week of a program, their logs
say which movements are ready for more, and which need less. They can set a goal, which gives them calories and
protein, and log their weight. The start page shows the days around today as cards, and asks about missed sessions. A
day that is still to come can be changed without changing the program. People also see their progress: the best set of
each time that they did a movement. That was the last planned step of this first version. The
[calendar](calendar.md) has been started: people can sign in and see the workouts of each week. Showing meals
comes next, once the recipe app can plan them. That app is built, apart from the meal plan for the week and logging what
was eaten.

**The order:**

1. [Workouts](workouts.md): plan programs, log workouts and see progress
2. [Calendar](calendar.md): a weekly planner that shows the workouts
3. Meal plan for the week, in the [recipe app](recipes.md) and then in the weekly planner, next to the workouts
4. Sync the [calendar](calendar.md) with Google, and then with Apple
5. Logging what was really eaten, with its calories and protein. See [recipes](recipes.md).
6. [Trainers](trainers-and-creators.md), in the workout app, free at first. This starts with the shared place
   that knows who trains whom, and includes a view of each client's week.
7. [Styling](styling.md): how all three apps look, and a closer look at accessibility
8. [Trainer meal plans](trainers-and-creators.md), also free at first: trainers send meal plans to their clients, and review
   the past week with them. This is the last step before deployment.
9. [Deployment](deployment.md): the apps go online for real users
10. [Public recipes](recipes.md), with a way to report and remove them
11. [Creators](trainers-and-creators.md), in the recipe app, also free at first
12. [AI interface](ai-interface.md): for recipes and workouts. It needs the public address that deployment gives it.
13. Charging for some of it, once enough people use the apps

| App | Status |
|---|---|
| Login server | Built |
| [Recipes](recipes.md) | Built, apart from the meal plan for the week and logging what was eaten, which may go into the workout app |
| [Workouts](workouts.md) | First version built. What comes later is under "Target" on its page. |
| [Calendar](calendar.md) | Started. It shows the workouts of each week. |
| [AI interface](ai-interface.md) | Not started. It comes after deployment. |
