import { hasWords } from "@lifesync/shared/text";
import type { ListedRecipe } from "./recipes";
import { addTag, hasTag } from "./tags";

/** What someone is looking for. Whatever is empty isn't searched by. */
export interface RecipeSearch {
  title: string;
  ingredient: string;
  tags: string[];
}

export const emptySearch: RecipeSearch = { title: "", ingredient: "", tags: [] };

/** Reads a search from the page's address. */
export function readSearch(address: URLSearchParams): RecipeSearch {
  const text = (name: string) => address.get(name)?.trim() ?? "";
  const tags = address.getAll("tag").reduce<string[]>((read, tag) => addTag(read, tag, []), []);
  return { title: text("title"), ingredient: text("ingredient"), tags };
}

/** The part of the page's address that keeps a search, for example "?title=soup&tag=French". */
export function writeSearch({ title, ingredient, tags }: RecipeSearch) {
  const filled = [["title", title.trim()], ["ingredient", ingredient.trim()], ...tags.map((tag) => ["tag", tag])].filter(([, value]) => value);
  return filled.length === 0 ? "" : `?${new URLSearchParams(filled).toString()}`;
}

/** The recipes that match everything in the search, including every tag. */
export function findRecipes(recipes: ListedRecipe[], { title, ingredient, tags }: RecipeSearch) {
  return recipes.filter((recipe) =>
    hasWords(recipe.title, title)
    && (ingredient === "" || recipe.ingredientNames.some((name) => hasWords(name, ingredient)))
    && tags.every((tag) => hasTag(recipe.tags, tag)));
}
