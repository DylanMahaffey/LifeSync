import { describeIngredient, exactAmount, formatAmount, fractions, parseAmount, parseServings } from "./amounts";
import type { Ingredient, Recipe } from "./recipes";

export type ScalableRecipe = Recipe & { servings: number };

/** Without the number of servings, or any exact amount, there is nothing to work from. */
export const canScale = (recipe: Recipe): recipe is ScalableRecipe =>
  recipe.servings !== null && recipe.ingredients.some(({ amount }) => amount !== null);

/** Scaling by the number of people. Any other choice is an ingredient, by its place in the recipe. */
export const byPeople = "people";

/** How much someone wants to make. */
export interface Scale {
  /** What to multiply each amount by. */
  factor: number;
  /** The number of people, or how much there is of the ingredient. */
  amount: number;
  ingredient: Ingredient | null;
}

/**
 * The ingredients that a recipe can be scaled by, with the choice that stands for each, such as "ingredient-1". It isn't
 * only a number, because JavaScript moves those to the front of the list.
 */
export const scalableIngredients = ({ ingredients }: Recipe) =>
  ingredients.flatMap((ingredient, index) =>
    ingredient.amount === null ? [] : [{ by: `ingredient-${String(index + 1)}`, ingredient, amount: ingredient.amount }]);

/** Null when the choice doesn't exist, or the amount can't be used. */
export function findScale(recipe: ScalableRecipe, by: string, typed: string): Scale | null {
  if (by === byPeople) {
    const amount = parseServings(typed);
    return amount === null ? null : { amount, ingredient: null, factor: amount / recipe.servings };
  }

  const chosen = scalableIngredients(recipe).find((choice) => choice.by === by);
  const amount = parseAmount(typed);
  return chosen === undefined || amount === null
    ? null
    : { amount, ingredient: chosen.ingredient, factor: exactAmount(amount) / exactAmount(chosen.amount) };
}

/** Reads the scale from the page's address. Anyone can type one, so it is null when it makes no sense. */
export const readScale = (recipe: ScalableRecipe, address: URLSearchParams) =>
  findScale(recipe, address.get("by") ?? "", address.get("amount") ?? "");

/** The part of the page's address that keeps a scale, for example "?by=people&amount=6". */
export const writeScale = (by: string, typed: string) => `?${new URLSearchParams({ by, amount: typed.trim() }).toString()}`;

/** Grams and milliliters are weighed or measured in whole numbers, and kilograms and liters in hundredths. */
function roundAmount(amount: number, unit: Ingredient["unit"]) {
  if (unit === "gram" || unit === "milliliter") {
    return { rounded: amount < 10 ? Math.round(amount * 10) / 10 : Math.round(amount), smallest: 0.1 };
  }

  if (unit === "kilogram" || unit === "liter") {
    return { rounded: Math.round(amount * 100) / 100, smallest: 0.01 };
  }

  const whole = Math.floor(amount);
  const choices = [0, ...fractions.map(([top, bottom]) => top / bottom), 1].map((part) => whole + part);
  const distance = (choice: number) => Math.abs(choice - amount);
  return { rounded: choices.reduce((best, choice) => (distance(choice) < distance(best) ? choice : best)), smallest: 1 / 8 };
}

/** The ingredient as it should be shown. An amount that is too small to measure is never shown as 0. */
function scaleIngredient(ingredient: Ingredient, scale: Scale) {
  if (ingredient.amount === null || scale.factor === 1) {
    return ingredient;
  }

  if (ingredient === scale.ingredient) {
    return { ...ingredient, amount: scale.amount };
  }

  const amount = Number((exactAmount(ingredient.amount) * scale.factor).toFixed(6)); // Without tiny calculation errors.
  const { rounded, smallest } = roundAmount(amount, ingredient.unit);
  return amount < smallest ? { ...ingredient, amount: smallest, lessThan: true } : { ...ingredient, amount: rounded };
}

export const scaleIngredients = (recipe: Recipe, scale: Scale) =>
  recipe.ingredients.map((ingredient) => scaleIngredient(ingredient, scale));

/** For example "750 g chicken, enough for about 6 people". */
export function describeScale(recipe: ScalableRecipe, { factor, amount, ingredient }: Scale) {
  const exact = Number((recipe.servings * factor).toFixed(2));
  const people = Math.round(exact);
  const count = exact < 1 ? "less than 1 person" : `${people === exact ? "" : "about "}${String(people)} ${people === 1 ? "person" : "people"}`;
  return ingredient ? `${describeIngredient({ ...ingredient, amount, optional: false })}, enough for ${count}` : count;
}

/** What the form shows for a choice before anything is typed: the amount in the recipe. */
export function savedAmount(recipe: ScalableRecipe, by: string) {
  const chosen = scalableIngredients(recipe).find((choice) => choice.by === by);
  return chosen ? formatAmount(chosen.amount) : String(recipe.servings);
}
