import { parseAmount } from "./amounts";
import type { Ingredient, Recipe } from "./recipes";

/** One row of a list. The key stays the same when other rows are removed. */
type Row<T> = T & { key: string };

/** A recipe as it is being typed, before it is checked. */
export interface Draft {
  title: string;
  description: string;
  taste: Recipe["taste"] | "";
  method: Recipe["method"] | "";
  cuisine: NonNullable<Recipe["cuisine"]> | "";
  servings: string;
  ingredients: Row<{ amount: string; unit: NonNullable<Ingredient["unit"]> | ""; name: string }>[];
  steps: Row<{ text: string }>[];
}

/** Messages by the name of the field they are about. */
export type Errors = Partial<Record<string, string>>;

export const newIngredient = (): Draft["ingredients"][number] =>
  ({ key: crypto.randomUUID(), amount: "", unit: "", name: "" });

export const newStep = (): Draft["steps"][number] => ({ key: crypto.randomUUID(), text: "" });

export const newDraft = (): Draft => ({
  title: "",
  description: "",
  taste: "",
  method: "",
  cuisine: "",
  servings: "",
  ingredients: [newIngredient()],
  steps: [newStep()],
});

/** Returns the recipe to save, or what is wrong with it. Empty rows are left out. */
export function checkDraft(draft: Draft): { recipe: Omit<Recipe, "id"> } | { errors: Errors } {
  const { taste, method } = draft;
  const errors: Errors = {};
  if (!draft.title.trim()) {
    errors["title"] = "Enter a title.";
  }

  const servings = draft.servings.trim() === "" ? null : Number(draft.servings);
  if (servings !== null && !(Number.isInteger(servings) && servings >= 1 && servings <= 1000)) {
    errors["servings"] = "Enter a whole number from 1 to 1000, or leave this empty.";
  }

  const ingredients: Ingredient[] = [];
  for (const { key, amount, unit, name } of draft.ingredients) {
    const parsed = amount.trim() === "" ? null : parseAmount(amount);
    if (parsed === null && amount.trim() !== "") {
      errors[`amount-${key}`] = "Enter an amount like 2, 1.5 or 1/2.";
    }

    if (name.trim()) {
      ingredients.push({ amount: parsed, unit: unit || null, name });
    } else if (amount.trim() || unit) {
      errors[`name-${key}`] = "Enter what the ingredient is, or remove it.";
    }
  }

  if (!taste) {
    errors["taste"] = "Choose sweet, savory or both.";
  }

  if (!method) {
    errors["method"] = "Choose cooking, baking or both.";
  }

  if (!taste || !method || Object.keys(errors).length > 0) {
    return { errors };
  }

  return {
    recipe: {
      title: draft.title,
      description: draft.description || null,
      taste,
      method,
      cuisine: draft.cuisine || null,
      servings,
      ingredients,
      steps: draft.steps.map(({ text }) => text).filter((text) => text.trim()),
    },
  };
}
