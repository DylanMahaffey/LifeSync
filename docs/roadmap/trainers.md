# Trainers app

An app of its own, where personal trainers and coaches work with their clients. It isn't part of the workout app or the
recipe app: clients keep using those, and trainers use this app to see what a client shares and to plan for them. It is
built after the [deployment](deployment.md) and [public recipes](recipes.md), for the workout app and the recipe app,
and can cover more apps later.

It isn't only for the gym. A session can be a sport or a class, so it also suits coaches of activities such as cycling
or Jiu Jitsu. See [Sessions](workouts.md#sessions-before-deployment).

## Tiers

Trainers subscribe to a tier for each app that they want to work with clients on. Clients never pay for it.

- **Workouts:** build programs for clients, review their past logs, and see their goals and what is planned next
- **Meals:** build a meal plan for a client's week, and review past plans and what the client logged. A plan can have a
  snack allowance: any food, up to a number of calories. This tier also shows the client's goal for calories and protein,
  if the client shares it.
- **Later apps** can get a tier of their own

Nobody pays at first, so that the app brings people in. Trainers who join before charging starts give feedback and help
decide what is built. In return, they are grandfathered in: the trainer features stay free for them forever.

## Working with a client

- Clients accept an invitation, see what their trainer can see, and can stop sharing at any time. They share workouts
  and meals separately.
- Trainers see a client's week on one page: the workouts that were logged and the meals that were eaten, each compared
  with what was planned, and the calories and protein of each day compared with the client's goal. They only see what
  their tiers cover and the client shares.
- Trainers can leave a comment about the week
- Nobody loses their own recipes, programs or logs, also when they stop working together or a subscription ends

## Needed first

- Several sessions a day in the [workout app](workouts.md#sessions-before-deployment), the meal plan in the
  [recipe app](recipes.md), and logging what was eaten. All of them come before deployment.
- The app knows who trains whom, who joined early and who has which tier. The workout app and the recipe app keep their
  own data, so they need a safe way to let a trainer in, only for clients who agreed.
- A payment service, before charging starts

## To decide when it starts

- Whether a client can have more than one trainer, such as a coach for a sport and another for strength
- What a trainer can still do with their clients when a subscription ends
- Whether "free forever" for early trainers also covers the tiers of later apps
- What a tier costs, whether there is a lower price for several, and whether the number of clients matters
