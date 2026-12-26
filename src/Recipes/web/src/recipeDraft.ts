import { formatAmount, parseAmount, parseServings } from "./amounts";
import { isGrams, macroKeys, parseMacro, type Macros } from "./macros";
import type { Ingredient, Recipe, RecipeContent } from "./recipes";
import { addTag, mostTags } from "./tags";

/** One row of a list. The key stays the same when other rows are removed. */
type Row<T> = T & { key: string };

export const amountTypes = { exact: "Exact", toTaste: "To taste", described: "Describe it" };

/** An ingredient as it is being typed. Only the fields of its amount type are shown and saved. */
interface IngredientDraft {
  /** Whether everything is shown, and not only what most ingredients need. */
  allOptions: boolean;
  amountType: keyof typeof amountTypes;
  amount: string;
  unit: NonNullable<Ingredient["unit"]> | "";
  amountText: string;
  optional: boolean;
  name: string;
}

/** A recipe as it is being typed, before it is checked. */
export interface Draft {
  title: string;
  hasDescription: boolean; // Whether the field is shown.
  description: string;
  tags: string[];
  /** A tag that is typed but not added yet. */
  typedTag: string;
  servings: string;
  /** Null when the person doesn't want them. */
  macros: Record<keyof Macros, string> | null;
  ingredients: Row<IngredientDraft>[];
  steps: Row<{ text: string }>[];
}

/** Messages by the name of the field they are about. */
export type Errors = Partial<Record<string, string>>;

export const newIngredient = (): Draft["ingredients"][number] =>
  ({ key: crypto.randomUUID(), allOptions: false, amountType: "exact", amount: "", unit: "", amountText: "", optional: false, name: "" });

export const newStep = (): Draft["steps"][number] => ({ key: crypto.randomUUID(), text: "" });

/** Makes something for each of the macros. */
const eachMacro = <T>(make: (macro: keyof Macros) => T) =>
  Object.fromEntries(macroKeys.map((macro) => [macro, make(macro)])) as Record<keyof Macros, T>;

export const newMacros = () => eachMacro(() => "");

export const newDraft = (): Draft => ({
  title: "",
  hasDescription: false,
  description: "",
  tags: [],
  typedTag: "",
  servings: "",
  macros: null,
  ingredients: [newIngredient()],
  steps: [newStep()],
});

/** A saved recipe, ready to be changed. Everything that is filled in is shown. */
export const draftOf = (recipe: Recipe): Draft => ({
  title: recipe.title,
  hasDescription: recipe.description !== null,
  description: recipe.description ?? "",
  tags: recipe.tags,
  typedTag: "",
  servings: recipe.servings === null ? "" : String(recipe.servings),
  macros: recipe.macros && eachMacro((macro) => String(recipe.macros?.[macro])),
  ingredients: recipe.ingredients.map(({ amount, unit, amountText, toTaste, optional, name }) => ({
    ...newIngredient(),
    allOptions: toTaste || amountText !== null || optional,
    amountType: toTaste ? "toTaste" : amountText === null ? "exact" : "described",
    amount: amount === null ? "" : formatAmount(amount),
    unit: unit ?? "",
    amountText: amountText ?? "",
    optional,
    name,
  })),
  steps: recipe.steps.map((text) => ({ ...newStep(), text })),
});

/** Returns the macros to save, or null without them. Adds what is wrong with them to the errors. */
function checkMacros(typed: Draft["macros"], errors: Errors) {
  return typed && eachMacro((macro) => {
    const amount = parseMacro(macro, typed[macro]);
    if (amount === null) {
      errors[macro] = isGrams(macro) ? "Enter a number from 0 to 1000, like 12 or 12.5." : "Enter a whole number from 0 to 10000.";
    }

    return amount ?? 0;
  });
}

/** Returns the ingredient to save, or null for an empty row. Adds what is wrong with it to the errors. */
function checkIngredient({ key, amountType, optional, name, ...typed }: Draft["ingredients"][number], errors: Errors) {
  const amount = amountType === "exact" ? typed.amount.trim() : "";
  const unit = amountType === "exact" ? typed.unit : "";
  const amountText = amountType === "described" ? typed.amountText.trim() : "";
  if (!name.trim() && !amount && !unit && !optional && amountType === "exact") {
    return null;
  }

  const parsed = amount ? parseAmount(amount) : null;
  if (amount && parsed === null) {
    errors[`amount-${key}`] = "Enter an amount like 2, 1.5 or 1/2.";
  }

  if (amountType === "described" && !amountText) {
    errors[`amountText-${key}`] = "Describe the amount, for example: a handful.";
  }

  if (!name.trim()) {
    errors[`name-${key}`] = "Enter what the ingredient is, or remove it.";
  }

  return { amount: parsed, unit: unit || null, amountText: amountText || null, toTaste: amountType === "toTaste", optional, name };
}

/** Returns the recipe to save, or what is wrong with it. Empty rows are left out. A tag is spelled like the known ones. */
export function checkDraft(draft: Draft, knownTags: string[]): { recipe: RecipeContent } | { errors: Errors } {
  const errors: Errors = {};
  if (!draft.title.trim()) {
    errors["title"] = "Enter a title.";
  }

  const tags = addTag(draft.tags, draft.typedTag, knownTags);
  if (tags.length > mostTags) {
    errors["tags"] = `Use ${String(mostTags)} tags at most.`;
  }

  const servings = parseServings(draft.servings);
  if (servings === null && (draft.macros || draft.servings.trim() !== "")) {
    errors["servings"] = `Enter a whole number from 1 to 1000, or ${draft.macros ? "remove the macros" : "leave this empty"}.`;
  }

  const macros = checkMacros(draft.macros, errors);

  const ingredients = draft.ingredients.map((row) => checkIngredient(row, errors)).filter((row) => row !== null);

  if (Object.keys(errors).length > 0) {
    return { errors };
  }

  return {
    recipe: {
      title: draft.title,
      description: draft.description || null,
      tags,
      servings,
      macros,
      ingredients,
      steps: draft.steps.map(({ text }) => text).filter((text) => text.trim()),
    },
  };
}
