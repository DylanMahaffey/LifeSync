import { Link, useLoaderData } from "react-router";
import { describeIngredient } from "./amounts";
import { NotFoundPage } from "./NotFoundPage";
import { Page } from "./Page";
import { RecipeFacts } from "./RecipeFacts";
import { recipeAddress, recipesAddress, type Recipe } from "./recipes";

export function RecipePage() {
  const recipe = useLoaderData<Recipe | null>();
  if (!recipe) {
    return <NotFoundPage />;
  }

  const { title, description, servings, ingredients, steps } = recipe;
  return (
    <Page heading={title}>
      <RecipeFacts recipe={recipe} />
      <div className="actions">
        <Link className="button" to={`${recipeAddress(recipe)}/edit`}>Edit recipe</Link>
        <Link className="button secondary" to={`${recipeAddress(recipe)}/delete`}>Delete recipe</Link>
      </div>
      {servings !== null && <p>Serves {servings}</p>}
      {description !== null && <p className="written">{description}</p>}
      {ingredients.length > 0 && (
        <>
          <h2>Ingredients</h2>
          <ul>{ingredients.map((ingredient, index) => <li key={index}>{describeIngredient(ingredient)}</li>)}</ul>
        </>
      )}
      {steps.length > 0 && (
        <>
          <h2>Steps</h2>
          <ol>{steps.map((step, index) => <li key={index} className="written">{step}</li>)}</ol>
        </>
      )}
      <p><Link to={recipesAddress(recipe.username)}>Back to your recipes</Link></p>
    </Page>
  );
}
