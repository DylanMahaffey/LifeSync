import { formatAmount, parseAmount, parseServings } from "./amounts";
import { hasMacros, parseGrams, weigh, type Food } from "./foods";
import { isGrams, macroKeys, parseMacro, type Macros } from "./macros";
import { isCalculated, type Ingredient, type Recipe, type RecipeContent } from "./recipes";
import { addTag, mostTags } from "./tags";

/** One row of a list. The key stays the same when other rows are removed. */
type Row<T> = T & { key: string };

export const amountTypes = { exact: "Exact", toTaste: "To taste", described: "Describe it" };

export const macroSources = { calculated: "Calculate from the ingredients", typed: "Type them in" };

/** The food of an ingredient as it is being looked up. It is only shown and saved when macros are calculated. */
interface FoodDraft {
  search: string;
  /** Null until one of the foods that were found is picked. */
  chosen: Food | null;
  grams: string;
}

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
  food: FoodDraft;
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
  /** Where the macros come from. Null when the person doesn't want them. */
  macroSource: keyof typeof macroSources | null;
  /** Only shown and saved when they are typed in. */
  macros: Record<keyof Macros, string>;
  ingredients: Row<IngredientDraft>[];
  steps: Row<{ text: string }>[];
}

/** Messages by the name of the field they are about. */
export type Errors = Partial<Record<string, string>>;

export const newIngredient = (): Draft["ingredients"][number] =>
  ({ key: crypto.randomUUID(), allOptions: false, amountType: "exact", amount: "", unit: "", amountText: "", optional: false, name: "", food: { search: "", chosen: null, grams: "" } });

export const newStep = (): Draft["steps"][number] => ({ key: crypto.randomUUID(), text: "" });

/** Makes something for each of the macros. */
const eachMacro = <T>(make: (macro: keyof Macros) => T) =>
  Object.fromEntries(macroKeys.map((macro) => [macro, make(macro)])) as Record<keyof Macros, T>;

const newMacros = () => eachMacro(() => "");

export const newDraft = (): Draft => ({
  title: "",
  hasDescription: false,
  description: "",
  tags: [],
  typedTag: "",
  servings: "",
  macroSource: null,
  macros: newMacros(),
  ingredients: [newIngredient()],
  steps: [newStep()],
});

const draftFood = (chosen: Food | undefined, grams: number | null | undefined): FoodDraft =>
  ({ search: chosen?.name ?? "", chosen: chosen ?? null, grams: grams ? String(grams) : "" });

/** The exact amount of an ingredient. Both are null for any other type of amount, and for what can't be read. */
export const exactPart = ({ amountType, amount, unit }: IngredientDraft) =>
  amountType === "exact" ? { amount: parseAmount(amount), unit: unit || null } : { amount: null, unit: null };

/**
 * Changes an ingredient. Its weight is worked out again when its amount or food changes, and emptied when that isn't
 * possible, so that an old weight never stays behind.
 */
export function changeIngredient(row: Draft["ingredients"][number], changes: Partial<IngredientDraft>): Draft["ingredients"][number] {
  const changed = { ...row, ...changes };
  const { chosen } = changed.food;
  if (chosen === row.food.chosen && (["amountType", "amount", "unit"] as const).every((part) => changed[part] === row[part])) {
    return changed;
  }

  const { amount, unit } = exactPart(changed);
  return { ...changed, food: { ...changed.food, grams: String((chosen && weigh(chosen, amount, unit)) ?? "") } };
}

/** A saved recipe, ready to be changed. Everything that is filled in is shown. */
export const draftOf = (recipe: Recipe): Draft => ({
  title: recipe.title,
  hasDescription: recipe.description !== null,
  description: recipe.description ?? "",
  tags: recipe.tags,
  typedTag: "",
  servings: recipe.servings === null ? "" : String(recipe.servings),
  macroSource: recipe.macros && (isCalculated(recipe) ? "calculated" : "typed"),
  macros: recipe.macros && !isCalculated(recipe) ? eachMacro((macro) => String(recipe.macros?.[macro])) : newMacros(),
  ingredients: recipe.ingredients.map(({ amount, unit, amountText, toTaste, optional, name, food }) => ({
    ...newIngredient(),
    allOptions: toTaste || amountText !== null || optional,
    amountType: toTaste ? "toTaste" : amountText === null ? "exact" : "described",
    amount: amount === null ? "" : formatAmount(amount),
    unit: unit ?? "",
    amountText: amountText ?? "",
    optional,
    name,
    food: draftFood(recipe.foods.find(({ id }) => id === food?.id), food?.grams),
  })),
  steps: recipe.steps.map((text) => ({ ...newStep(), text })),
});

/** Returns the macros to save, or null when they aren't typed in. Adds what is wrong with them to the errors. */
function checkMacros({ macroSource, macros: typed }: Draft, errors: Errors) {
  return macroSource !== "typed" ? null : eachMacro((macro) => {
    const amount = parseMacro(macro, typed[macro]);
    if (amount === null) {
      errors[macro] = isGrams(macro) ? "Enter a number from 0 to 1000, like 12 or 12.5." : "Enter a whole number from 0 to 10000.";
    }

    return amount ?? 0;
  });
}

/** Returns the food to save, or null for an optional ingredient without one. Adds what is wrong with it to the errors. */
function checkFood({ key, optional, food: { search, chosen, grams } }: Draft["ingredients"][number], errors: Errors): Ingredient["food"] {
  if (!chosen) {
    if (!optional || search.trim()) {
      errors[`food-${key}`] = "Pick a food from the suggestions.";
    }

    return null;
  }

  const weight = hasMacros(chosen) ? parseGrams(grams) : null;
  if (hasMacros(chosen) && weight === null) {
    errors[`grams-${key}`] = "Enter the weight in grams, like 150 or 12.5.";
  }

  return { id: chosen.id, grams: weight };
}

/** Returns the ingredient to save, or null for an empty row. Adds what is wrong with it to the errors. */
function checkIngredient(row: Draft["ingredients"][number], needsFood: boolean, errors: Errors) {
  const { key, amountType, optional, name, ...typed } = row;
  const amount = amountType === "exact" ? typed.amount.trim() : "";
  const unit = amountType === "exact" ? typed.unit : "";
  const amountText = amountType === "described" ? typed.amountText.trim() : "";
  if (!name.trim() && !amount && !unit && !optional && amountType === "exact" && !(needsFood && typed.food.search.trim())) {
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

  return { amount: parsed, unit: unit || null, amountText: amountText || null, toTaste: amountType === "toTaste", optional, name, food: needsFood ? checkFood(row, errors) : null };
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
  if (servings === null && (draft.macroSource || draft.servings.trim() !== "")) {
    errors["servings"] = `Enter a whole number from 1 to 1000, or ${draft.macroSource ? "remove the macros" : "leave this empty"}.`;
  }

  const macros = checkMacros(draft, errors);

  const isCalculating = draft.macroSource === "calculated";
  const ingredients = draft.ingredients.map((row) => checkIngredient(row, isCalculating, errors)).filter((row) => row !== null);
  if (isCalculating && ingredients.every(({ optional }) => optional)) {
    errors["macroSource"] = "Add an ingredient that isn't optional, or type in the macros.";
  }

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
