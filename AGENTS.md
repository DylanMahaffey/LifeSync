# Project map

LifeSync is several web apps, and later their mobile apps, that share one login. So far it has the login server, the
recipe app, the start of the workout app, and a small sample app. This page says where things are. [README.md](README.md) says how to run and test them.

**The working rules are in [CLAUDE.md](CLAUDE.md). Read them before changing anything.**

## Where to go

| To... | Go to |
|---|---|
| Change how people sign up, sign in or edit their profile | [src/LoginServer/Pages/Account](src/LoginServer/Pages/Account), with shared account logic in [Accounts](src/LoginServer/Accounts) |
| Change how apps sign people in, or what tokens contain | [src/LoginServer/OpenId](src/LoginServer/OpenId) |
| Change what is stored about a person | [src/LoginServer/Data](src/LoginServer/Data), then add a migration as the README shows |
| Change what a username may be | [Usernames.cs](src/LoginServer/Accounts/Usernames.cs) |
| Change emails, or how they are sent | [AccountEmails.cs](src/LoginServer/Accounts/AccountEmails.cs) for the words, [Email](src/LoginServer/Email) for the sending |
| Change server settings, rate limits or security headers | [src/LoginServer/Hosting](src/LoginServer/Hosting), put together in [Program.cs](src/LoginServer/Program.cs) |
| Change what the recipe app shows | [src/Recipes/web/src](src/Recipes/web/src), written in React and TypeScript. [routes.tsx](src/Recipes/web/src/routes.tsx) says which address shows which page |
| Change what the recipe form asks for, or how it is checked | [RecipeForm.tsx](src/Recipes/web/src/RecipeForm.tsx) and [recipeDraft.ts](src/Recipes/web/src/recipeDraft.ts) |
| Change what recipes can be searched by, or what matches | [recipeSearch.ts](src/Recipes/web/src/recipeSearch.ts) and [SearchForm.tsx](src/Recipes/web/src/SearchForm.tsx) |
| Change how a recipe is scaled, or how amounts are rounded | [scaling.ts](src/Recipes/web/src/scaling.ts) and [ScaleForm.tsx](src/Recipes/web/src/ScaleForm.tsx) |
| Change how an ingredient links to another recipe, or what counts as a loop | [RecipeLinks.cs](src/Recipes/RecipeLinks.cs), and `suggestNames` in [recipeDraft.ts](src/Recipes/web/src/recipeDraft.ts) |
| Change how macros are calculated, also through linked recipes, or which optional ingredients are mentioned | [MacroCalculator.cs](src/Recipes/MacroCalculator.cs) |
| Change how an ingredient's food is picked, remembered or weighed | [FoodFields.tsx](src/Recipes/web/src/FoodFields.tsx), [recipeDraft.ts](src/Recipes/web/src/recipeDraft.ts) and [foods.ts](src/Recipes/web/src/foods.ts) |
| Change which foods can be found, or which come first | [src/Recipes/Foods](src/Recipes/Foods) |
| Change which macros a recipe has, or what may be typed in | [macros.ts](src/Recipes/web/src/macros.ts) and [RecipeInput.cs](src/Recipes/RecipeInput.cs), both together |
| Change the tags that everyone gets as suggestions, or how tags are compared | [tags.ts](src/Recipes/web/src/tags.ts) and [TagField.tsx](src/Recipes/web/src/TagField.tsx) |
| Change how fields suggest things while typing | [SuggestingInput.tsx](src/Shared/web/SuggestingInput.tsx), for every app |
| Change how every app's forms are saved, or how things are deleted | [useForm.ts](src/Shared/web/useForm.ts) and [DeletePage.tsx](src/Shared/web/DeletePage.tsx) |
| Change how a page makes the ID of something new, or which IDs are allowed | [ids.ts](src/Shared/web/ids.ts) and [NewIdAttribute.cs](src/Shared/NewIdAttribute.cs), both together |
| Change the layout, landing page, form fields or colors of every app | [src/Shared/web](src/Shared/web). [appRoutes.tsx](src/Shared/web/appRoutes.tsx) puts an app's own pages into it |
| Add a unit | [recipes.ts](src/Recipes/web/src/recipes.ts) and [Recipe.cs](src/Recipes/Data/Recipe.cs), both together |
| Change what the workout app shows | [src/Workouts/web/src](src/Workouts/web/src). [routes.tsx](src/Workouts/web/src/routes.tsx) says which address shows which page |
| Change what a day template asks for, or how it is checked | [DayForm.tsx](src/Workouts/web/src/DayForm.tsx) and [dayDraft.ts](src/Workouts/web/src/dayDraft.ts) |
| Change the weeks of a program, which week it is now, or what the start page shows | [ProgramPage.tsx](src/Workouts/web/src/ProgramPage.tsx), [DashboardPage.tsx](src/Workouts/web/src/DashboardPage.tsx) and [program.ts](src/Workouts/web/src/program.ts), with [ProgramEndpoints.cs](src/Workouts/ProgramEndpoints.cs) on the server |
| Change how programs are listed, created, copied, renamed, deleted or switched | [programPages.tsx](src/Workouts/web/src/programPages.tsx) and [programs.ts](src/Workouts/web/src/programs.ts), with [SavedProgramEndpoints.cs](src/Workouts/SavedProgramEndpoints.cs) on the server |
| Change how sets, reps and weights are filled in, checked or shown | [NumbersPage.tsx](src/Workouts/web/src/NumbersPage.tsx) and [numbers.ts](src/Workouts/web/src/numbers.ts), with the limits in [NumbersInput.cs](src/Workouts/NumbersInput.cs) |
| Change how a workout is logged set by set | [LogPage.tsx](src/Workouts/web/src/LogPage.tsx), with what it fills in for the next set or a swapped movement in [logging.ts](src/Workouts/web/src/logging.ts) |
| Change which workouts someone can begin | [BeginPage.tsx](src/Workouts/web/src/BeginPage.tsx), and `planWorkout` in [workouts.ts](src/Workouts/web/src/workouts.ts) |
| Change how a finished workout is logged, corrected or shown | [WorkoutForm.tsx](src/Workouts/web/src/WorkoutForm.tsx) and [workoutPages.tsx](src/Workouts/web/src/workoutPages.tsx) |
| Change how logged workouts are saved or read, and who may do it | [WorkoutEndpoints.cs](src/Workouts/WorkoutEndpoints.cs), with the rules for what is allowed in [WorkoutInput.cs](src/Workouts/WorkoutInput.cs) |
| Change when a movement gets a plus or a minus after a program, or the popup about it | [Progression.cs](src/Workouts/Progression.cs) has the rules, and [SuggestionEndpoints.cs](src/Workouts/SuggestionEndpoints.cs) finds the logs. [Rounds.cs](src/Workouts/Rounds.cs) says when a program is finished. [SuggestionMark.tsx](src/Workouts/web/src/SuggestionMark.tsx) and [SuggestionPopup.tsx](src/Workouts/web/src/SuggestionPopup.tsx) show them |
| Change how calories and protein are calculated, or their limits | [Nutrition.cs](src/Workouts/Nutrition.cs), after reading [decision 13](docs/decisions/0013-calories-and-protein.md) |
| Change what a goal asks for | [GoalForm.tsx](src/Workouts/web/src/GoalForm.tsx) and [goal.ts](src/Workouts/web/src/goal.ts), with [GoalInput.cs](src/Workouts/GoalInput.cs) and [GoalEndpoints.cs](src/Workouts/GoalEndpoints.cs) on the server |
| Change how a goal and its numbers are shown, also on the start page | [goalPages.tsx](src/Workouts/web/src/goalPages.tsx) |
| Change how body weight is logged, shown or compared from week to week | [WeightCard.tsx](src/Workouts/web/src/WeightCard.tsx) on the start page, [WeightPage.tsx](src/Workouts/web/src/WeightPage.tsx) and [weight.ts](src/Workouts/web/src/weight.ts), with [WeightEndpoints.cs](src/Workouts/WeightEndpoints.cs) and [WeightInput.cs](src/Workouts/WeightInput.cs) on the server |
| Change what people agree to before anything about their body is stored | [GoalForm.tsx](src/Workouts/web/src/GoalForm.tsx) and [WeightPage.tsx](src/Workouts/web/src/WeightPage.tsx), then raise the version in [agreement.ts](src/Workouts/web/src/agreement.ts) and [Agreement.cs](src/Workouts/Agreement.cs) |
| Change which movements are suggested, or the field for them | [movements.ts](src/Workouts/web/src/movements.ts) and [MovementField.tsx](src/Workouts/web/src/MovementField.tsx) |
| Change how day templates are saved or read, and who may do it | [DayEndpoints.cs](src/Workouts/DayEndpoints.cs), with the rules for what is allowed in [DayInput.cs](src/Workouts/DayInput.cs) |
| Change what the workout app stores | [src/Workouts/Data](src/Workouts/Data), then add a migration as the README shows |
| Change the workout app's server | [src/Workouts/Program.cs](src/Workouts/Program.cs) |
| Change the recipe app's server | [src/Recipes/Program.cs](src/Recipes/Program.cs) |
| Change how the apps sign people in | [SignIn.cs](src/Shared/SignIn.cs), which every app but the sample uses |
| Change how the apps send their pages, or their security headers | [ReactPages.cs](src/Shared/ReactPages.cs) |
| Change how recipes are saved or read, and who may do it | [RecipeEndpoints.cs](src/Recipes/RecipeEndpoints.cs), with the rules for what is allowed in [RecipeInput.cs](src/Recipes/RecipeInput.cs) |
| Change how a recipe's web address is made from its title | [Slugs.cs](src/Shared/Slugs.cs), and [RecipeAddresses.cs](src/Recipes/RecipeAddresses.cs) for repeated titles |
| Change what is stored about a recipe | [src/Recipes/Data](src/Recipes/Data), then add a migration as the README shows |
| See how an app uses the login server | [samples/SampleApp/Program.cs](samples/SampleApp/Program.cs) |
| Add a unit or integration test | [tests/LoginServer.Tests](tests/LoginServer.Tests), [tests/Recipes.Tests](tests/Recipes.Tests) or [tests/Workouts.Tests](tests/Workouts.Tests). [AppFactory.cs](tests/Recipes.Tests/AppFactory.cs) runs an app for its tests |
| Add a test of a React page | Next to the page, in the app's `web/src` folder or in [src/Shared/web](src/Shared/web), named `<Page>.test.tsx` |
| Add a browser test | [tests/EndToEnd.Tests](tests/EndToEnd.Tests) |
| Check that a new page is accessible | Add it to [AccessibilityTests.cs](tests/EndToEnd.Tests/AccessibilityTests.cs) |
| Try a change without touching real data | [tests/temporary-apps.mjs](tests/temporary-apps.mjs) |
| Change the checks that run on GitHub | [.github/workflows](.github/workflows) |
| Change the review that runs before each push | [change-reviewer.md](.claude/agents/change-reviewer.md) |
| Add or upgrade a package | [Directory.Packages.props](Directory.Packages.props) for .NET, or [package.json](package.json) for React, after asking (rule 8) |
| See what is planned, and what is being built now | [docs/roadmap.md](docs/roadmap.md) |
| Find out why something was built this way, or record a big choice | [docs/decisions](docs/decisions/README.md) |
| Change the code style or lint rules | [.editorconfig](.editorconfig) for C#, or [eslint.config.js](eslint.config.js) for React |

## Easy to get wrong

- Each new app or service gets its own folder in `src` and keeps its own data. Only the login server reads the login
  database.
- Code in `src/Shared` is part of every app that uses it, so it knows nothing about recipes or any other app's data. See
  [decision 10](docs/decisions/0010-shared-code.md).
- Every stored item gets a version 7 UUID as its ID, never a counted number or a fully random UUID. See
  [decision 7](docs/decisions/0007-version-7-ids.md).
- The `wwwroot` folder of the recipe and workout apps is made by the build. Change their `web` folder instead.
- Each new address in an app's `routes.tsx` must also be listed in its `Program.cs`.
- Tests use a real PostgreSQL in Docker, so Docker must be running.
- Emails are printed in the login server's terminal during development, never sent.

Update this page when a folder is added, moved or removed.
