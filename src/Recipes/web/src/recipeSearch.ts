import { cuisines, methods, tastes, type ListedRecipe } from "./recipes";

// Recipes that are both are found by either, so "both" isn't a choice here.
export const searchTastes = { sweet: tastes.sweet, savory: tastes.savory };
export const searchMethods = { cooking: methods.cooking, baking: methods.baking };

/** What someone is looking for. Whatever is "" isn't searched by. */
export interface RecipeSearch {
  title: string;
  ingredient: string;
  taste: keyof typeof searchTastes | "";
  method: keyof typeof searchMethods | "";
  cuisine: keyof typeof cuisines | "";
}

export const emptySearch: RecipeSearch = { title: "", ingredient: "", taste: "", method: "", cuisine: "" };

/** Reads a search from the page's address. Anyone can type one, so choices that don't exist are left out. */
export function readSearch(address: URLSearchParams): RecipeSearch {
  const text = (name: string) => address.get(name)?.trim() ?? "";
  const choice = <T extends string>(name: string, choices: Record<T, string>) =>
    Object.hasOwn(choices, text(name)) ? (text(name) as T) : "";
  return {
    title: text("title"),
    ingredient: text("ingredient"),
    taste: choice("taste", searchTastes),
    method: choice("method", searchMethods),
    cuisine: choice("cuisine", cuisines),
  };
}

/** The part of the page's address that keeps a search, for example "?title=soup". */
export function writeSearch(search: RecipeSearch) {
  const filled = Object.entries(search).map(([name, value]: [string, string]) => [name, value.trim()]).filter(([, value]) => value);
  return filled.length === 0 ? "" : `?${new URLSearchParams(filled).toString()}`;
}

/** Leaves out what people often type differently: capitals, apostrophes, and accents on Latin letters, as in Slugs.cs. */
const simplify = (text: string) =>
  text.normalize("NFD").toLowerCase().replace(/['’]/g, "").replace(/([a-z])\p{M}+/gu, "$1").normalize();

/** Whether a text has every word, in any order. Parts of words count, so "tomato" finds "tomatoes". */
function hasWords(text: string, words: string) {
  const simplified = simplify(text);
  return simplify(words).split(/\s+/).every((word) => simplified.includes(word));
}

export function findRecipes(recipes: ListedRecipe[], { title, ingredient, taste, method, cuisine }: RecipeSearch) {
  return recipes.filter((recipe) =>
    hasWords(recipe.title, title)
    && (ingredient === "" || recipe.ingredientNames.some((name) => hasWords(name, ingredient)))
    && (taste === "" || recipe.taste === taste || recipe.taste === "both")
    && (method === "" || recipe.method === method || recipe.method === "both")
    && (cuisine === "" || recipe.cuisine === cuisine));
}
