import type { RouteObject } from "react-router";
import { DashboardPage } from "./DashboardPage";
import { DeleteRecipePage } from "./DeleteRecipePage";
import { EditRecipePage } from "./EditRecipePage";
import { ErrorPage } from "./ErrorPage";
import { Layout } from "./Layout";
import { NotFoundPage } from "./NotFoundPage";
import { RecipeForm } from "./RecipeForm";
import { RecipePage } from "./RecipePage";
import { loadRecipe, loadRecipes, loadSuggestions, openRecipe, openStartPage } from "./recipes";
import { SignedIn } from "./SignedIn";
import { findUser, loadUser } from "./user";

// List each new address in src/Recipes/Program.cs too, or the server answers that it doesn't exist.
export const routes: RouteObject[] = [
  {
    id: "root",
    middleware: [findUser],
    loader: loadUser,
    shouldRevalidate: () => true, // Someone can sign out in another tab.
    Component: Layout,
    ErrorBoundary: ErrorPage,
    HydrateFallback: () => null, // Shows nothing until the server has said who is signed in.
    children: [
      {
        Component: SignedIn,
        children: [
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
        ],
      },
      { path: "*", Component: NotFoundPage },
    ],
  },
];
