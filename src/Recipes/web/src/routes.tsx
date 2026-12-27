import { appRoutes } from "@lifesync/shared/appRoutes";
import { DashboardPage } from "./DashboardPage";
import { DeleteRecipePage } from "./DeleteRecipePage";
import { EditRecipePage } from "./EditRecipePage";
import { RecipeForm } from "./RecipeForm";
import { RecipePage } from "./RecipePage";
import { loadRecipe, loadRecipes, loadSuggestions, openRecipe, openStartPage } from "./recipes";

export const app = {
  name: "LifeSync Recipes",
  description: "Keep your recipes in one place and plan when to cook them.",
};

// List each new address in src/Recipes/Program.cs too, or the server answers that it doesn't exist.
export const routes = appRoutes(app, [
  { index: true, loader: openStartPage, element: null },
  {
    id: "suggestions", // Loads what the form suggests.
    loader: loadSuggestions,
    children: [
      { path: "recipes/new", element: <RecipeForm heading="Add a recipe" /> },
      { path: "recipes/:username/:slug/edit", loader: loadRecipe, Component: EditRecipePage },
    ],
  },
  { path: "recipes/:username", loader: loadRecipes, Component: DashboardPage },
  { path: "recipes/:username/:slug", loader: openRecipe, Component: RecipePage },
  { path: "recipes/:username/:slug/delete", loader: loadRecipe, Component: DeleteRecipePage },
]);
