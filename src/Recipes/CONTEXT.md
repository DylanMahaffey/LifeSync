# Recipe app: a .NET server, with React pages in `web`

What it should do is in the [roadmap](../../docs/roadmap/recipes.md).

| To change | Pages, in [web/src](web/src) | Server |
|---|---|---|
| Which address shows which page | `routes.tsx` | [Program.cs](Program.cs) |
| Saving and reading recipes, and who may | `recipes.ts` | [RecipeEndpoints.cs](RecipeEndpoints.cs) |
| What the form asks for, and its limits | `RecipeForm.tsx`, `recipeDraft.ts` | [RecipeInput.cs](RecipeInput.cs) |
| Search | `recipeSearch.ts`, `SearchForm.tsx` | |
| Scaling and rounding | `scaling.ts`, `ScaleForm.tsx`, `amounts.ts` | |
| Links to other recipes, and loops | `suggestNames` in `recipeDraft.ts` | [RecipeLinks.cs](RecipeLinks.cs) |
| Macros | `macros.ts`, `MacroFields.tsx` | [MacroCalculator.cs](MacroCalculator.cs) |
| Picking and weighing a food | `FoodFields.tsx`, `foods.ts` | [Foods](Foods), after [decision 9](../../docs/decisions/0009-usda-food-data.md) |
| The meal plan of this week and next week | `MealsPage.tsx`, `MealForm.tsx`, `mealPages.tsx`, `meals.ts` | [MealEndpoints.cs](MealEndpoints.cs), with the limits in [MealInput.cs](MealInput.cs) |
| When the start page asks to plan | `weekToPlan` in `meals.ts`, `PlanCard.tsx` | |
| Tags | `tags.ts`, `TagField.tsx` | [RecipeInput.cs](RecipeInput.cs) |
| A recipe's web address | | [RecipeAddresses.cs](RecipeAddresses.cs), and [Slugs.cs](../Shared/Slugs.cs) |
| What is stored | | [Data](Data), then [add a migration](../../docs/reference/database.md) |

**Tests:** pages next to their file, the server in [tests/Recipes.Tests](../../tests/Recipes.Tests), and
`RecipesTests.cs` in the browser tests.

## Change these together

- **Limits:** the form and the server have the same ones, such as `macros.ts` and `RecipeInput.cs`.
- **Which days can be planned:** `canPlan` in `meals.ts` and [MealInput.cs](MealInput.cs).
- **Units:** [recipes.ts](web/src/recipes.ts) and [Recipe.cs](Data/Recipe.cs).

## Easy to get wrong

- The build makes `wwwroot`. Change `web` instead.
- Each new address in `routes.tsx` must also be listed in `Program.cs`, and its page in the
  [accessibility tests](../../tests/CONTEXT.md).
- `Foods/foods.json` is large and made by a script. Never read it whole.
