import { useLoaderData } from "react-router";
import { NotFoundPage } from "./NotFoundPage";
import { RecipeForm } from "./RecipeForm";
import type { Recipe } from "./recipes";

export function EditRecipePage() {
  const recipe = useLoaderData<Recipe | null>();
  return recipe ? <RecipeForm key={recipe.id} heading={`Edit ${recipe.title}`} saved={recipe} /> : <NotFoundPage />;
}
