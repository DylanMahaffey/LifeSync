import type { ListedRecipe } from "./recipes";
import { hasWords, simplify } from "./text";

// The limits are the same as in src/Recipes/RecipeInput.cs. Change both together.
export const mostTags = 20;
export const tagLength = 30;

/** Suggested to everyone. People can also make up their own. */
const commonTags = [
  "Sweet", "Savory", "Cooking", "Baking",
  "African", "American", "British", "Caribbean", "Chinese", "Eastern European", "French", "German", "Greek", "Indian",
  "Italian", "Japanese", "Korean", "Latin American", "Mediterranean", "Mexican", "Middle Eastern", "Nordic", "Spanish",
  "Thai", "Vietnamese",
];

const isSame = (tag: string) => (other: string) => simplify(tag) === simplify(other);

export const hasTag = (tags: string[], tag: string) => tags.some(isSame(tag));

/** Adds what was typed, spelled like a tag that is already known. Changes nothing if it is empty or already there. */
export function addTag(tags: string[], typed: string, known: string[]) {
  const tag = typed.trim();
  return tag === "" || hasTag(tags, tag) ? tags : [...tags, known.find(isSame(tag)) ?? tag];
}

/** The tags to suggest to someone: the common ones, and those of their own recipes. */
export const knownTags = (recipes: ListedRecipe[]) =>
  recipes.flatMap(({ tags }) => tags)
    .reduce((known, tag) => addTag(known, tag, []), commonTags)
    .toSorted((a, b) => a.localeCompare(b));

/** The known tags that match what was typed and aren't chosen yet. */
export const suggestTags = (known: string[], chosen: string[], typed: string) =>
  known.filter((tag) => hasWords(tag, typed.trim()) && !hasTag(chosen, tag));
