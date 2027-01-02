# Roadmap

What LifeSync is meant to become, and what is being built now. Work goes one piece at a time, in the order below.
Each app or topic has a page of its own. Read only the one that you work on, and
[Needed along the way](needed-along-the-way.md), which says what has to be ready before some of the steps.

What the first three apps do comes first, and how they look comes after that. Then they go online. Public recipes, the
trainers app, creators and the gardening app come later. Until the styling, the automatic accessibility tests and the
WCAG guidelines are enough. See [Styling](styling.md).

**Now:** the first version of the [workout app](workouts.md) is built. People can sign in, make day templates,
plan one week or more that repeat, with sets, reps and weights, and log their workouts, also when they do something
else than planned. They can keep several programs and switch between them. After the last week of a program, their logs
say which movements are ready for more, and which need less. They can set a goal, which gives them calories and
protein, and log their weight. The start page shows the days around today as cards, and asks about missed sessions. A
day that is still to come can be changed without changing the program. People also see their progress: the best set of
each time that they did a movement. That was the last planned step of this first version. The
[calendar](calendar.md) has been started: people can sign in and see the workouts of each week, and the
events of the Google calendars that they choose. In the recipe app, people can
plan the meals of this week and next week. The rest of the [meal plan](recipes.md#first-version) comes next, then logging
what was eaten. Syncing with an Apple calendar is
[postponed](calendar.md#apple-calendar-postponed), so it isn't in the order.

**The order:**

1. Meal plan for the week, in the [recipe app](recipes.md) and then in the calendar, next to the workouts
2. Logging what was really eaten, with its calories and protein. People use it on their own, without a trainer, and can
   look back at it later. See [recipes](recipes.md).
3. [Sessions](workouts.md#sessions-before-deployment) in the workout app: several a day, a time of day, and sessions
   without movements, such as a class
4. [AI interface](ai-interface.md): for recipes and workouts
5. [Styling](styling.md): how all three apps look, and a closer look at accessibility
6. [Deployment](deployment.md): the apps go online for real users. An AI that runs elsewhere can then
   connect too.
7. [Public recipes](recipes.md), with a way to report and remove them
8. The [trainers app](trainers.md), where trainers and coaches work with clients on their workouts and meals
9. [Creators](creators.md), in the recipe app
10. Plan the [gardening app](gardening.md)

Charging for some of it starts once enough people use the apps.

| App | Status |
|---|---|
| Login server | Built |
| [Recipes](recipes.md) | Built, apart from the rest of the meal plan and logging what was eaten, which may go into the workout app |
| [Workouts](workouts.md) | First version built. [Sessions](workouts.md#sessions-before-deployment) come before deployment. |
| [Calendar](calendar.md) | Started. It shows the workouts of each week, and the events from Google Calendar. |
| [Trainers](trainers.md) | Not started. It comes after deployment. |
| [Gardening](gardening.md) | An idea. It is planned after the trainers app and creators. |
| [AI interface](ai-interface.md) | Not started. It comes before styling and deployment. |
