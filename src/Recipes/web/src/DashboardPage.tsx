import { Link, useLoaderData } from "react-router";
import { Page } from "./Page";
import { RecipeFacts } from "./RecipeFacts";
import type { RecipeSummary } from "./recipes";

export function DashboardPage() {
  const recipes = useLoaderData<RecipeSummary[]>();
  return (
    <Page heading="Your recipes">
      <p><Link className="button" to="/recipes/new">Add a recipe</Link></p>
      {recipes.length === 0 ? <p>You don't have any recipes yet.</p> : (
        <ul className="recipes">
          {recipes.map((recipe) => (
            <li key={recipe.id}>
              <h2><Link to={`/recipes/${recipe.id}`}>{recipe.title}</Link></h2>
              <RecipeFacts recipe={recipe} />
            </li>
          ))}
        </ul>
      )}
    </Page>
  );
}
