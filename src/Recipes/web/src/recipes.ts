import { replace, type LoaderFunctionArgs } from "react-router";
import { getJson } from "./server";
import { findUsername } from "./user";

// The choices are the same as in src/Recipes/Data/Recipe.cs. Change both together.

export const tastes = { sweet: "Sweet", savory: "Savory", both: "Sweet and savory" };

export const methods = { cooking: "Cooking", baking: "Baking", both: "Cooking and baking" };

export const cuisines = {
  african: "African",
  american: "American",
  british: "British",
  caribbean: "Caribbean",
  chinese: "Chinese",
  easternEuropean: "Eastern European",
  french: "French",
  german: "German",
  greek: "Greek",
  indian: "Indian",
  italian: "Italian",
  japanese: "Japanese",
  korean: "Korean",
  latinAmerican: "Latin American",
  mediterranean: "Mediterranean",
  mexican: "Mexican",
  middleEastern: "Middle Eastern",
  nordic: "Nordic",
  spanish: "Spanish",
  thai: "Thai",
  vietnamese: "Vietnamese",
  other: "Other",
};

/** Each unit's name for one, and for more than one. */
export const units = {
  teaspoon: ["teaspoon", "teaspoons"],
  tablespoon: ["tablespoon", "tablespoons"],
  fluidOunce: ["fluid ounce", "fluid ounces"],
  cup: ["cup", "cups"],
  pint: ["pint", "pints"],
  quart: ["quart", "quarts"],
  milliliter: ["ml", "ml"],
  liter: ["liter", "liters"],
  gram: ["g", "g"],
  kilogram: ["kg", "kg"],
  ounce: ["ounce", "ounces"],
  pound: ["pound", "pounds"],
  pinch: ["pinch", "pinches"],
  clove: ["clove", "cloves"],
  slice: ["slice", "slices"],
  can: ["can", "cans"],
  package: ["package", "packages"],
} as const;

/** Where a recipe is, for example /recipes/ada/tomato-soup. The server makes the last part from the title. */
export interface RecipeAddress {
  username: string;
  slug: string;
}

export interface RecipeSummary extends RecipeAddress {
  id: string;
  title: string;
  taste: keyof typeof tastes;
  method: keyof typeof methods;
  cuisine: keyof typeof cuisines | null;
}

/** A recipe in someone's list. The ingredients are only there to search by. */
export interface ListedRecipe extends RecipeSummary {
  ingredientNames: string[];
}

/** Has an exact amount, an amount in words, "to taste", or none of them. */
export interface Ingredient {
  amount: number | null;
  unit: keyof typeof units | null;
  amountText: string | null;
  toTaste: boolean;
  optional: boolean;
  name: string;
}

export interface Recipe extends RecipeSummary {
  description: string | null;
  servings: number | null;
  ingredients: Ingredient[];
  steps: string[];
  /** Says which version this is, so that an edit can't replace a newer one. */
  updatedAtUtc: string;
}

/** What someone can fill in. The server decides the rest. */
export type RecipeContent = Omit<Recipe, "id" | "updatedAtUtc" | keyof RecipeAddress>;

export const recipesAddress = (username: string) => `/recipes/${username}`;

/** Encoded, because a redirect can't contain letters of every alphabet. */
export const recipeAddress = ({ username, slug }: RecipeAddress) =>
  `${recipesAddress(username)}/${encodeURIComponent(slug)}`;

/** Sends people who are signed in to their own recipes. Everyone else sees the landing page. */
export function openStartPage({ context }: LoaderFunctionArgs) {
  const username = findUsername(context);
  return username === null ? null : replace(recipesAddress(username));
}

/** Null when there is nothing to show at the address: it is someone else's, or nobody is signed in. */
async function load({ context, params }: LoaderFunctionArgs) {
  const parts = [params["username"], params["slug"]].filter((part) => part !== undefined);
  return findUsername(context) === null ? null : getJson(`/api/recipes/${parts.map(encodeURIComponent).join("/")}`);
}

export const loadRecipes = async (args: LoaderFunctionArgs) => (await load(args)) as ListedRecipe[] | null;

export const loadRecipe = async (args: LoaderFunctionArgs) => (await load(args)) as Recipe | null;

/** Also corrects the address, when the recipe has been renamed since the link was made. */
export async function openRecipe(args: LoaderFunctionArgs) {
  const recipe = await loadRecipe(args);
  const { username = "", slug = "" } = args.params;
  return recipe && recipeAddress(recipe) !== recipeAddress({ username, slug }) ? replace(recipeAddress(recipe)) : recipe;
}

const send = (method: string, address: string, content: unknown) =>
  fetch(address, { method, headers: { "Content-Type": "application/json" }, body: JSON.stringify(content) });

/** Adds a recipe, or replaces the version that was opened for editing. */
export function saveRecipe(recipe: RecipeContent, opened?: Recipe) {
  return opened
    ? send("PUT", `/api/recipes/${opened.id}`, { updatedAtUtc: opened.updatedAtUtc, recipe })
    : send("POST", "/api/recipes", recipe);
}

export const deleteRecipe = (id: string) => fetch(`/api/recipes/${id}`, { method: "DELETE" });
