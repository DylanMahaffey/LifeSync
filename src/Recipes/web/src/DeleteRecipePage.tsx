import { DeletePage } from "@lifesync/shared/DeletePage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Link, useLoaderData } from "react-router";
import { deleteRecipe, recipeAddress, recipesAddress, type Recipe } from "./recipes";

export function DeleteRecipePage() {
  const recipe = useLoaderData<Recipe | null>();
  if (!recipe) {
    return <NotFoundPage />;
  }

  const { id, username, title, usedIn } = recipe;
  return (
    <DeletePage thing="recipe" title={title} send={() => deleteRecipe(id)} next={recipesAddress(username)} back={recipeAddress(recipe)}>
      <p>If it is in your meal plan, its name stays there, but without a link.</p>
      {usedIn.length > 0 && (
        <>
          <p>{usedIn.length === 1 ? "1 of your recipes uses" : `${String(usedIn.length)} of your recipes use`} it as an ingredient. Its name will stay there, but without a link:</p>
          <ul>{usedIn.map((other) => <li key={other.id}><Link to={recipeAddress({ username, slug: other.slug })}>{other.title}</Link></li>)}</ul>
        </>
      )}
    </DeletePage>
  );
}
