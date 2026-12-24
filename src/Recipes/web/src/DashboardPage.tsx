import { Link, useLoaderData } from "react-router";
import { NotFoundPage } from "./NotFoundPage";
import { Page } from "./Page";
import { RecipeFacts } from "./RecipeFacts";
import { recipeAddress, type RecipeSummary } from "./recipes";

export function DashboardPage() {
  const recipes = useLoaderData<RecipeSummary[] | null>();
  if (!recipes) {
    return <NotFoundPage />;
  }

  return (
    <Page heading="Your recipes">
      <p><Link className="button" to="/recipes/new">Add a recipe</Link></p>
      {recipes.length === 0 ? <p>You don't have any recipes yet.</p> : (
        <ul className="recipes">
          {recipes.map((recipe) => (
            <li key={recipe.id}>
              <h2><Link to={recipeAddress(recipe)}>{recipe.title}</Link></h2>
              <RecipeFacts recipe={recipe} />
            </li>
          ))}
        </ul>
      )}
    </Page>
  );
}
