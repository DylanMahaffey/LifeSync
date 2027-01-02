import { getJson, sendJson } from "@lifesync/shared/server";
import { distinct } from "@lifesync/shared/text";
import { findUsername, getOwnJson } from "@lifesync/shared/user";
import { replace, useRouteLoaderData, type LoaderFunctionArgs } from "react-router";
import type { Food, FoodLabel } from "./foods";
import type { Macros } from "./macros";
import { knownTags } from "./tags";

/** Each unit's name for one, and for more than one. The units are the same as in src/Recipes/Data/Recipe.cs. Change both together. */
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
  tags: string[];
}

/** A recipe in someone's list. The ingredients are only there to search by, and the rest to link to it. */
export interface ListedRecipe extends RecipeSummary, RecipeLink {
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
  /** What to calculate macros with. Null unless the recipe's macros are calculated. */
  food: IngredientFood | null;
  /** Another recipe of the same person, if that is what the ingredient is. */
  linkedRecipeId: string | null;
}

/** Another recipe of the same person, and what is needed to count its macros. */
export interface RecipeLink {
  id: string;
  slug: string;
  title: string;
  servings: number | null;
  hasMacros: boolean;
}

/** Which food an ingredient is, and how much of it goes in. It has an ID, a label, or servings of the linked recipe. */
interface IngredientFood {
  id: number | null;
  label: FoodLabel | null;
  /** Only null for servings, and for a food without any macros, like salt. */
  grams: number | null;
  /** Stays when the linked recipe is deleted. */
  servings: number | null;
}

export interface Recipe extends RecipeSummary {
  description: string | null;
  servings: number | null;
  /** Empty unless the person wants them. */
  macros: Macros | null;
  /** Why the macros can't be calculated. Null when they can, or when nobody wants them. */
  macrosProblem: string | null;
  /** What one serving contains with an optional ingredient, for each one that makes a difference. */
  macrosWithOptional: { name: string; macros: Macros }[];
  ingredients: Ingredient[];
  /** The foods that the ingredients are. */
  foods: Food[];
  /** The recipes that the ingredients link to. */
  linkedRecipes: RecipeLink[];
  /** The recipes that have this one as an ingredient. */
  usedIn: RecipeLink[];
  steps: string[];
  /** Says which version this is, so that an edit can't replace a newer one. */
  updatedAtUtc: string;
}

/** What someone can fill in. The server decides the rest. */
export type RecipeContent = Omit<Recipe, "id" | "updatedAtUtc" | "macrosWithOptional" | "macrosProblem" | "foods" | "linkedRecipes" | "usedIn" | keyof RecipeAddress>;

/** Whether another recipe has the same title, so that the title alone doesn't say which one it is. */
export const isRepeated = ({ id, title }: RecipeLink, recipes: RecipeLink[]) => recipes.some((other) => other.id !== id && other.title === title);

/** Whether the macros come from the ingredients, and weren't typed in. */
export const isCalculated = ({ ingredients }: RecipeContent) => ingredients.some(({ food }) => food !== null);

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
function load({ context, params }: LoaderFunctionArgs) {
  const parts = [params["username"], params["slug"]].filter((part) => part !== undefined);
  return getOwnJson(context, `/api/recipes/${parts.map(encodeURIComponent).join("/")}`);
}

export const loadRecipes = async (args: LoaderFunctionArgs) => (await load(args)) as ListedRecipe[] | null;

/** What the recipe form suggests while typing. */
interface Suggestions {
  tags: string[];
  ingredients: string[];
  /** The person's recipes, which can be ingredients too. */
  recipes: RecipeLink[];
  used: UsedIngredients;
}

/** What the person last calculated each of their ingredients with, newest first. */
export interface UsedIngredients {
  ingredients: Ingredient[];
  foods: Food[];
}

/** Only the common tags if the person's recipes can't be loaded, so that the form still opens. */
export async function loadSuggestions({ context }: LoaderFunctionArgs): Promise<Suggestions> {
  const username = findUsername(context);
  const load = (address: string) => (username === null ? null : getJson(address).catch(() => null));
  const [answer, used] = await Promise.all([load(`/api${recipesAddress(username ?? "")}`), load("/api/ingredients")]);
  const recipes = (answer ?? []) as ListedRecipe[];
  return {
    tags: knownTags(recipes),
    ingredients: distinct(recipes.flatMap(({ ingredientNames }) => ingredientNames)),
    recipes,
    used: (used ?? { ingredients: [], foods: [] }) as UsedIngredients,
  };
}

export const useSuggestions = () => useRouteLoaderData("suggestions") as Suggestions;

export const loadRecipe = async (args: LoaderFunctionArgs) => (await load(args)) as Recipe | null;

/** Also corrects the address, when the recipe has been renamed since the link was made. */
export async function openRecipe(args: LoaderFunctionArgs) {
  const recipe = await loadRecipe(args);
  const { username = "", slug = "" } = args.params;
  return recipe && recipeAddress(recipe) !== recipeAddress({ username, slug }) ? replace(recipeAddress(recipe)) : recipe;
}

/** Sending a recipe again with the same ID replaces it, instead of adding it twice. */
export const addRecipe = (id: string, recipe: RecipeContent) => sendJson("POST", "/api/recipes", { id, recipe });

/** Replaces the version that was opened for editing. */
export const editRecipe = ({ id, updatedAtUtc }: Recipe, recipe: RecipeContent) =>
  sendJson("PUT", `/api/recipes/${id}`, { updatedAtUtc, recipe });

export const deleteRecipe = (id: string) => fetch(`/api/recipes/${id}`, { method: "DELETE" });
