import { newRow, type Row } from "@lifesync/shared/rows";
import { hasWords, simplify } from "@lifesync/shared/text";
import type { Errors } from "@lifesync/shared/useForm";
import { exactAmount, formatAmount, parseAmount, parseServings, roundToSaved } from "./amounts";
import { hasMacros, isWeight, noMeasures, parseGrams, roundGrams, weigh, type Food } from "./foods";
import { isGrams, macroKeys, parseMacro, type Macros } from "./macros";
import { isCalculated, isRepeated, type Ingredient, type Recipe, type RecipeContent, type RecipeLink, type UsedIngredients } from "./recipes";
import { addTag, mostTags } from "./tags";

export const amountTypes = { exact: "Exact", toTaste: "To taste", described: "Describe it" };

export const macroSources = { calculated: "Calculate from the ingredients", typed: "Type them in" };

/** The food of an ingredient as it is being looked up. It is only shown and saved when macros are calculated. */
interface FoodDraft {
  search: string;
  /** Null until one of the foods that were found is picked. */
  chosen: Food | null;
  /** What its label says, when that is typed in instead. */
  label: Record<"grams" | keyof Macros, string> | null;
  grams: string;
  /** Whether it was filled in from the person's other recipes, and not changed since. */
  isRemembered: boolean;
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
  /** The recipe that it links to. Only set by picking one, never by typing its name. */
  linked: RecipeLink | null;
  /** How many servings of that recipe go in. Only shown and saved when macros are calculated. */
  linkedServings: string;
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

const newFood = (): FoodDraft => ({ search: "", chosen: null, label: null, grams: "", isRemembered: false });

export const newIngredient = (): Draft["ingredients"][number] =>
  newRow({ allOptions: false, amountType: "exact", amount: "", unit: "", amountText: "", optional: false, name: "", linked: null, linkedServings: "", food: newFood() });

export const newStep = (): Draft["steps"][number] => newRow({ text: "" });

/** Makes something for each of the macros. */
const eachMacro = <T>(make: (macro: keyof Macros) => T) =>
  Object.fromEntries(macroKeys.map((macro) => [macro, make(macro)])) as Record<keyof Macros, T>;

const newMacros = () => eachMacro(() => "");

export const newLabel = () => ({ grams: "", ...newMacros() });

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

function draftFood(saved: Ingredient["food"], foods: Food[]): FoodDraft {
  const chosen = foods.find(({ id }) => id === saved?.id) ?? null;
  const label = saved?.label;
  return {
    search: chosen?.name ?? "",
    chosen,
    label: label ? { grams: String(label.grams), ...eachMacro((macro) => String(label[macro])) } : null,
    grams: String(saved?.grams ?? ""),
    isRemembered: false,
  };
}

/** The exact amount of an ingredient. Both are null for any other type of amount, and for what can't be read. */
export const exactPart = ({ amountType, amount, unit }: IngredientDraft) =>
  amountType === "exact" ? { amount: parseAmount(amount), unit: unit || null } : { amount: null, unit: null };

const isSameSource = (food: FoodDraft, other: FoodDraft) =>
  food.chosen?.id === other.chosen?.id && (food.label === null) === (other.label === null);

/** What the person used before for an ingredient with this name, newest first. */
const findUsed = (name: string, { ingredients, foods }: UsedIngredients) =>
  ingredients.filter((used) => simplify(used.name) === simplify(name.trim())).map((used) => ({ ...used, food: draftFood(used.food, foods) }));

/**
 * The name of an ingredient, or else of its food. A food that was typed but not picked counts too, because the error about
 * the food says enough.
 */
const nameOf = ({ name, food }: IngredientDraft) => (name.trim() ? name : food.chosen?.name ?? food.search);

/**
 * What an ingredient weighs, as text for its field. If the person said before what this food weighs in this unit, that
 * counts, unless the unit is a weight itself. Empty when it isn't clear.
 */
function weighIngredient(row: IngredientDraft, used: UsedIngredients) {
  const { amount, unit } = exactPart(row);
  const measured = row.food.label ? noMeasures : row.food.chosen;
  if (!measured || amount === null) {
    return "";
  }

  const before = isWeight(unit) ? undefined : findUsed(nameOf(row), used)
    .find((other) => other.unit === unit && other.amount !== null && other.food.grams !== "" && isSameSource(other.food, row.food));
  const grams = before?.amount
    ? roundGrams(Number(before.food.grams) / exactAmount(before.amount) * exactAmount(amount))
    : weigh(measured, amount, unit);
  return String(grams ?? "");
}

/** Fills in the food that the person used before for this name. Leaves a food alone that they looked up themselves. */
export function recallFood(row: Draft["ingredients"][number], used: UsedIngredients): Draft["ingredients"][number] {
  const { isRemembered, chosen, label, search } = row.food;
  if (!isRemembered && (chosen || label || search)) {
    return row;
  }

  const [last] = findUsed(row.name, used);
  const recalled = { ...row, food: last ? { ...last.food, isRemembered: true } : newFood() };
  return { ...recalled, food: { ...recalled.food, grams: weighIngredient(recalled, used) } };
}

/** How many servings of the linked recipe an amount is: 1/2 of a dough that serves 4 is 2. Empty when it isn't clear. */
function countServings(row: IngredientDraft) {
  const { amount, unit } = exactPart(row);
  return amount === null || unit !== null || !row.linked?.servings ? "" : formatAmount(roundToSaved(exactAmount(amount) * row.linked.servings));
}

/**
 * Changes an ingredient. Its weight or servings are worked out again when its amount, food or link changes, and emptied
 * when that isn't possible, so that an old one never stays behind.
 */
export function changeIngredient(
  row: Draft["ingredients"][number], changes: Partial<IngredientDraft>, used: UsedIngredients,
): Draft["ingredients"][number] {
  const changed = changeFood(row, changes, used);
  return isSameAmount(changed, row) && changed.linked?.id === row.linked?.id ? changed : { ...changed, linkedServings: countServings(changed) };
}

const isSameAmount = (row: IngredientDraft, other: IngredientDraft) =>
  (["amountType", "amount", "unit"] as const).every((part) => row[part] === other[part]);

function changeFood(
  row: Draft["ingredients"][number], changes: Partial<IngredientDraft>, used: UsedIngredients,
): Draft["ingredients"][number] {
  const changed = { ...row, ...changes, food: changes.food ? { ...changes.food, isRemembered: false } : row.food };
  if (changed.name !== row.name) {
    return recallFood(changed, used);
  }

  return isSameAmount(changed, row) && isSameSource(changed.food, row.food)
    ? changed
    : { ...changed, food: { ...changed.food, grams: weighIngredient(changed, used) } };
}

/** Something to suggest for a name, and what picking it fills in. */
interface NameSuggestion extends Pick<IngredientDraft, "name" | "linked"> {
  text: string;
}

/**
 * What to suggest for an ingredient's name: the names that the person used before, and their recipes to link to. Recipes
 * with the same title also show the last part of their address, which is never the same.
 */
export function suggestNames({ name, linked }: IngredientDraft, names: string[], recipes: RecipeLink[]): NameSuggestion[] {
  const typed = name.trim();
  return [
    ...names.filter((other) => other !== typed).map((other) => ({ text: other, name: other, linked: null })),
    ...recipes.filter(({ id }) => id !== linked?.id).map((recipe) => (
      { text: `${recipe.title} (your recipe${isRepeated(recipe, recipes) ? `, ${recipe.slug}` : ""})`, name: recipe.title, linked: recipe })),
  ].filter((suggestion) => hasWords(suggestion.name, typed)).toSorted((a, b) => a.text.localeCompare(b.text));
}

/** A saved recipe, ready to be changed. Everything that is filled in is shown. */
export const draftOf = (recipe: Recipe): Draft => ({
  title: recipe.title,
  hasDescription: recipe.description !== null,
  description: recipe.description ?? "",
  tags: recipe.tags,
  typedTag: "",
  servings: recipe.servings === null ? "" : String(recipe.servings),
  macroSource: isCalculated(recipe) ? "calculated" : recipe.macros && "typed",
  macros: recipe.macros && !isCalculated(recipe) ? eachMacro((macro) => String(recipe.macros?.[macro])) : newMacros(),
  ingredients: recipe.ingredients.map((ingredient) => draftIngredient(ingredient, recipe)),
  steps: recipe.steps.map((text) => ({ ...newStep(), text })),
});

function draftIngredient({ amount, unit, amountText, toTaste, optional, name, food, linkedRecipeId }: Ingredient, recipe: Recipe) {
  const row: Draft["ingredients"][number] = {
    ...newIngredient(),
    allOptions: toTaste || amountText !== null || optional,
    amountType: toTaste ? "toTaste" : amountText === null ? "exact" : "described",
    amount: amount === null ? "" : formatAmount(amount),
    unit: unit ?? "",
    amountText: amountText ?? "",
    optional,
    name,
    linked: recipe.linkedRecipes.find(({ id }) => id === linkedRecipeId) ?? null,
    food: draftFood(food, recipe.foods),
  };
  const isLeftOut = food === null && isCalculated(recipe); // An optional one, which can go without.
  return { ...row, linkedServings: isLeftOut ? "" : food?.servings ? formatAmount(food.servings) : countServings(row) };
}

/** Returns the macros to save. Adds what is wrong with them to the errors. The fields' names can start with something. */
function checkMacros(typed: Record<keyof Macros, string>, errors: Errors, start = "") {
  return eachMacro((macro) => {
    const amount = parseMacro(macro, typed[macro]);
    if (amount === null) {
      errors[start + macro] = isGrams(macro) ? "Enter a number from 0 to 1000, like 12 or 12.5." : "Enter a whole number from 0 to 10000.";
    }

    return amount ?? 0;
  });
}

/** Returns the food to save, or null for an optional ingredient without one. Adds what is wrong with it to the errors. */
function checkFood({ key, optional, food: { search, chosen, label, grams } }: Draft["ingredients"][number], errors: Errors): Ingredient["food"] {
  const checkWeight = () => {
    const weight = parseGrams(grams);
    if (weight === null) {
      errors[`grams-${key}`] = "Enter the weight in grams, like 150 or 12.5.";
    }

    return weight;
  };

  if (label) {
    const serving = parseGrams(label.grams, 0.1, 10_000);
    if (serving === null) {
      errors[`label-${key}-grams`] = "Enter what a serving weighs in grams, like 30.";
    }

    return { id: null, label: { grams: serving ?? 0, ...checkMacros(label, errors, `label-${key}-`) }, grams: checkWeight(), servings: null };
  }

  if (!chosen) {
    if (!optional || search.trim()) {
      errors[`food-${key}`] = "Pick a food from the suggestions, or copy from its label.";
    }

    return null;
  }

  return { id: chosen.id, label: null, grams: hasMacros(chosen) ? checkWeight() : null, servings: null };
}

/** Returns the servings of a linked recipe to save, or null for an optional one without. Adds what is wrong to the errors. */
function checkServings({ key, optional, linkedServings }: Draft["ingredients"][number], errors: Errors): Ingredient["food"] {
  if (optional && !linkedServings.trim()) {
    return null;
  }

  const servings = parseAmount(linkedServings);
  if (servings === null) {
    errors[`servings-${key}`] = "Enter a number of servings like 2, 1.5 or 1/2.";
  }

  return { id: null, label: null, grams: null, servings };
}

/** Returns the ingredient to save, or null for an empty row. Adds what is wrong with it to the errors. */
function checkIngredient(row: Draft["ingredients"][number], needsFood: boolean, errors: Errors) {
  const { key, amountType, optional, linked, ...typed } = row;
  const name = needsFood ? nameOf(row) : typed.name;
  const amount = amountType === "exact" ? typed.amount.trim() : "";
  const unit = amountType === "exact" ? typed.unit : "";
  const amountText = amountType === "described" ? typed.amountText.trim() : "";
  if (!name.trim() && !amount && !unit && !optional && amountType === "exact" && !(needsFood && (typed.food.search.trim() || typed.food.label))) {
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

  return { amount: parsed, unit: unit || null, amountText: amountText || null, toTaste: amountType === "toTaste", optional, name, food: needsFood ? (linked ? checkServings : checkFood)(row, errors) : null, linkedRecipeId: linked?.id ?? null };
}

/** Returns the recipe to save, or what is wrong with it. Empty rows are left out. A tag is spelled like the known ones. */
export function checkDraft(draft: Draft, knownTags: string[]): { content: RecipeContent } | { errors: Errors } {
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

  const macros = draft.macroSource === "typed" ? checkMacros(draft.macros, errors) : null;

  const isCalculating = draft.macroSource === "calculated";
  const ingredients = draft.ingredients.map((row) => checkIngredient(row, isCalculating, errors)).filter((row) => row !== null);
  if (isCalculating && ingredients.every(({ optional }) => optional)) {
    errors["macroSource"] = "Add an ingredient that isn't optional, or type in the macros.";
  }

  if (Object.keys(errors).length > 0) {
    return { errors };
  }

  return {
    content: {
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
