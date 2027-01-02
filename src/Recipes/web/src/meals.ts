import { addDays, countDays, isDate, mondayOf, readToday } from "@lifesync/shared/dates";
import { sendJson } from "@lifesync/shared/server";
import { hasWords } from "@lifesync/shared/text";
import { getOwnJson } from "@lifesync/shared/user";
import type { LoaderFunctionArgs } from "react-router";
import { isRepeated, loadRecipes, type RecipeAddress, type RecipeLink } from "./recipes";

/** Something that the person plans to eat. */
export interface Meal {
  id: string;
  date: string;
  /** Such as "18:30:00". Null when they didn't say what time. */
  time: string | null;
  /** The title of the recipe, if it is one. */
  name: string;
  recipe: (RecipeAddress & { id: string }) | null;
}

/** What someone can fill in. */
export interface MealContent {
  name: string;
  time: string | null;
  recipeId: string | null;
}

/** The longest name, the same as in src/Recipes/MealInput.cs. Change both together. */
export const longestName = 200;

export const nextMonday = (today: string) => addDays(mondayOf(today), 7);

/** Whether a meal can be added on a date: from today until the end of next week. The same as in src/Recipes/MealInput.cs. */
export const canPlan = (date: string, today: string) => isDate(date) && date >= today && date < addDays(nextMonday(today), 7);

/** The page of the week that a date is in. Earlier weeks have none. */
export const weekAddress = (date: string, today: string) => (date >= nextMonday(today) ? "/meals/next" : "/meals");

/** The meals of this week and next week, in the order to show them. Null when nobody is signed in. */
export const loadMeals = async ({ context }: LoaderFunctionArgs) =>
  (await getOwnJson(context, `/api/meals?from=${mondayOf(readToday())}`)) as Meal[] | null;

export const loadMeal = async ({ context, params }: LoaderFunctionArgs) =>
  (await getOwnJson(context, `/api/meals/${encodeURIComponent(params["id"] ?? "")}`)) as Meal | null;

/** What the start page shows. Without the meals if they can't be loaded, so that the recipes still show. */
export async function loadDashboard(args: LoaderFunctionArgs) {
  const [recipes, meals] = await Promise.all([loadRecipes(args), loadMeals(args).catch(() => null)]);
  return { recipes, meals };
}

/** Sending a meal again with the same ID replaces it, instead of adding it twice. */
export const addMeal = (id: string, date: string, meal: MealContent) => sendJson("POST", "/api/meals", { id, date, meal });

export const editMeal = (id: string, meal: MealContent) => sendJson("PUT", `/api/meals/${id}`, meal);

export const deleteMeal = (id: string) => fetch(`/api/meals/${id}`, { method: "DELETE" });

const friday = 4; // Days after Monday.
const sunday = 6;

/**
 * Which week the start page asks to plan, if any. One meal is enough to stop asking about a week. Next week's turn comes on
 * Friday, or on Sunday when this week has no meals, because it is nearly over then.
 */
export function weekToPlan(meals: Meal[], today: string): "this" | "next" | null {
  const [monday, next] = [mondayOf(today), nextMonday(today)];
  const hasThis = meals.some(({ date }) => date >= monday && date < next); // A page that was left open can still have last week's.
  const hasNext = meals.some(({ date }) => date >= next);
  const day = countDays(monday, today);
  return !hasThis && day < sunday ? "this"
    : !hasNext && day >= friday ? "next"
    : null;
}

interface RecipeSuggestion {
  text: string;
  recipe: RecipeLink;
}

/** The person's recipes that have the typed words. Those with the same title also show the last part of their address. */
export const suggestRecipes = (typed: string, recipes: RecipeLink[]): RecipeSuggestion[] =>
  recipes.filter(({ title }) => hasWords(title, typed.trim())).map((recipe) => (
    { text: isRepeated(recipe, recipes) ? `${recipe.title} (${recipe.slug})` : recipe.title, recipe }))
    .toSorted((a, b) => a.text.localeCompare(b.text));
