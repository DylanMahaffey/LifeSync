import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { useState } from "react";
import { Link, useLoaderData, useSearchParams } from "react-router";
import { describeAround, type ShownIngredient } from "./amounts";
import { describeMacros, isGrams, macroKeys, macroNames } from "./macros";
import { RecipeFacts } from "./RecipeFacts";
import { isCalculated, recipeAddress, recipesAddress, type Recipe } from "./recipes";
import { ScaleForm } from "./ScaleForm";
import { canScale, readScale, scaleIngredients } from "./scaling";

/** The key makes each recipe start fresh, without the answers or errors of the one before. */
export function RecipePage() {
  const recipe = useLoaderData<Recipe | null>();
  return recipe ? <SavedRecipe key={recipe.id} recipe={recipe} /> : <NotFoundPage />;
}

function SavedRecipe({ recipe }: { recipe: Recipe }) {
  const [address] = useSearchParams();
  const [hasErrors, setHasErrors] = useState(false);
  const { title, description, servings, macros, macrosProblem, steps } = recipe;
  const scale = canScale(recipe) ? readScale(recipe, address) : null;
  const ingredients = scale ? scaleIngredients(recipe, scale) : recipe.ingredients;
  return (
    <Page heading={title} hasErrors={hasErrors}>
      <RecipeFacts tags={recipe.tags} />
      <div className="actions">
        <Link className="button" to={`${recipeAddress(recipe)}/edit`}>Edit recipe</Link>
        <Link className="button secondary" to={`${recipeAddress(recipe)}/delete`}>Delete recipe</Link>
      </div>
      {servings !== null && <p>Serves {servings}</p>}
      {description !== null && <p className="written">{description}</p>}
      {canScale(recipe) && <ScaleForm recipe={recipe} scale={scale} onErrorChange={setHasErrors} />}
      {ingredients.length > 0 && (
        <>
          <h2>Ingredients</h2>
          <ul>{ingredients.map((ingredient, index) => <li key={index}><IngredientText recipe={recipe} ingredient={ingredient} /></li>)}</ul>
        </>
      )}
      {steps.length > 0 && (
        <>
          <h2>Steps</h2>
          <ol>{steps.map((step, index) => <li key={index} className="written">{step}</li>)}</ol>
        </>
      )}
      {macros && (
        <>
          <h2>Macros per serving</h2>
          <ul>
            {macroKeys.map((macro) => <li key={macro}>{macroNames[macro]}: {macros[macro]}{isGrams(macro) && " g"}</li>)}
            {recipe.macrosWithOptional.map((extra, index) => <li key={index}>with {extra.name}: {describeMacros(extra.macros)}</li>)}
          </ul>
          {isCalculated(recipe) && <p className="facts">Calculated from the ingredients{recipe.ingredients.some(({ optional }) => optional) && ", without the optional ones"}.</p>}
        </>
      )}
      {macrosProblem !== null && (
        <>
          <h2>Macros per serving</h2>
          <p>{macrosProblem}</p>
        </>
      )}
      <p><Link to={recipesAddress(recipe.username)}>Back to your recipes</Link></p>
    </Page>
  );
}

/** An ingredient as it is written in the list. Its name leads to the recipe that it links to. */
function IngredientText({ recipe: { username, linkedRecipes }, ingredient }: { recipe: Recipe; ingredient: ShownIngredient }) {
  const { before, after } = describeAround(ingredient);
  const linked = linkedRecipes.find(({ id }) => id === ingredient.linkedRecipeId);
  return <>{before}{linked ? <Link to={recipeAddress({ username, slug: linked.slug })}>{ingredient.name}</Link> : ingredient.name}{after}</>;
}
