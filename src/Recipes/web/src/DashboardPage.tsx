import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { Link, useLoaderData, useSearchParams } from "react-router";
import { loadDashboard } from "./meals";
import { PlanCard } from "./PlanCard";
import { RecipeFacts } from "./RecipeFacts";
import { recipeAddress, type ListedRecipe } from "./recipes";
import { findRecipes, readSearch, writeSearch } from "./recipeSearch";
import { SearchForm } from "./SearchForm";
import { knownTags } from "./tags";

export function DashboardPage() {
  const { recipes, meals } = useLoaderData<Awaited<ReturnType<typeof loadDashboard>>>();
  const [address] = useSearchParams();
  if (!recipes) {
    return <NotFoundPage />;
  }

  return (
    <Page heading="Your recipes">
      {meals && <PlanCard meals={meals} />}
      <div className="actions">
        <Link className="button" to="/recipes/new">Add a recipe</Link>
        <Link className="button secondary" to="/meals">Meal plan</Link>
      </div>
      {recipes.length === 0 ? <p>You don't have any recipes yet.</p> : (
        <>
          <SearchForm known={knownTags(recipes)} />
          <Results recipes={recipes} address={address} />
        </>
      )}
    </Page>
  );
}

function Results({ recipes, address }: { recipes: ListedRecipe[]; address: URLSearchParams }) {
  const search = readSearch(address);
  const found = findRecipes(recipes, search);
  const all = recipes.length === 1 ? "1 recipe" : `${String(recipes.length)} recipes`;
  const summary = writeSearch(search) === "" ? all
    : found.length === 0 ? "No recipes match your search."
    : `Showing ${String(found.length)} of ${all}`;
  return (
    <>
      <p role="status">{summary}</p>
      {found.length > 0 && (
        <ul className="cards">
          {found.map((recipe) => (
            <li key={recipe.id}>
              <h2><Link to={recipeAddress(recipe)}>{recipe.title}</Link></h2>
              <RecipeFacts tags={recipe.tags} />
            </li>
          ))}
        </ul>
      )}
    </>
  );
}
