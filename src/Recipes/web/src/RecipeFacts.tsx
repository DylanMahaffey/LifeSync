import { cuisines, methods, tastes, type RecipeSummary } from "./recipes";

/** What kind of recipe it is, for example "Savory · Baking · Italian". */
export function RecipeFacts({ recipe }: { recipe: RecipeSummary }) {
  const facts = [tastes[recipe.taste], methods[recipe.method], recipe.cuisine && cuisines[recipe.cuisine]];
  return <p className="facts">{facts.filter(Boolean).join(" · ")}</p>;
}
