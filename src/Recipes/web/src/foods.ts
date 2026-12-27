import { getJson } from "@lifesync/shared/server";
import { exactAmount } from "./amounts";
import { macroKeys, type Macros } from "./macros";
import type { Ingredient } from "./recipes";

/** A food from the USDA's data. The macros are for 100 grams. */
export interface Food extends Macros {
  id: number;
  name: string;
  /** What one "cup" or "clove" weighs, in grams. */
  weights: Record<string, number>;
}

/** What the label of a food says about one serving, for a food that the data doesn't have. */
export interface FoodLabel extends Macros {
  /** What that serving weighs. */
  grams: number;
}

/** A label doesn't say what a cup or a clove weighs. */
export const noMeasures: Measured = { weights: {} };

type Measured = Pick<Food, "weights">;
type Unit = NonNullable<Ingredient["unit"]>;

const gramsPerUnit: Partial<Record<Unit, number>> = { gram: 1, kilogram: 1000, ounce: 28.3495, pound: 453.592 };

const millilitersPerUnit: Partial<Record<Unit, number>> = {
  teaspoon: 4.92892, tablespoon: 14.7868, fluidOunce: 29.5735, cup: 236.588, pint: 473.176, quart: 946.353, milliliter: 1, liter: 1000,
};

/** What the USDA calls our units. */
const measureNames: Partial<Record<Unit, string[]>> = {
  teaspoon: ["tsp", "teaspoon"], tablespoon: ["tbsp", "tablespoon"], fluidOunce: ["fl oz"], cup: ["cup"], pint: ["pint"], quart: ["quart"],
  clove: ["clove"], slice: ["slice"], can: ["can"], package: ["package"],
};

const mostMeasures = 8;

/** The best matches come first. Null when the server can't answer. */
export const findFoods = async (search: string) =>
  (await getJson(`/api/foods?search=${encodeURIComponent(search)}`).catch(() => null)) as Food[] | null;

/** Whether its weight makes a difference. Salt and water have none. */
export const hasMacros = (food: Food) => macroKeys.some((macro) => food[macro] > 0);

/** What one of this unit weighs, if the food has exactly this measure. */
const weighExactly = ({ weights }: Measured, unit: Unit) =>
  measureNames[unit]?.map((name) => weights[name]).find((grams) => grams !== undefined);

/** What a volume weighs, going by the food's measure that is closest in size. */
function weighVolume(food: Measured, unit: Unit) {
  const size = millilitersPerUnit[unit];
  if (size === undefined) {
    return undefined;
  }

  const distance = (other: number) => Math.abs(Math.log(other / size));
  const [closest] = Object.entries(millilitersPerUnit)
    .flatMap(([other, milliliters]) => {
      const grams = weighExactly(food, other as Unit);
      return grams === undefined ? [] : [{ milliliters, grams }];
    })
    .toSorted((a, b) => distance(a.milliliters) - distance(b.milliliters));
  return closest && closest.grams / closest.milliliters * size;
}

/** Small amounts, like a teaspoon of pepper, keep two decimals. */
export const roundGrams = (grams: number) => Number(grams.toFixed(grams < 1 ? 2 : 1));

/** Whether a unit is a weight, so that it is the same for every food. */
export const isWeight = (unit: Unit | null) => unit !== null && unit in gramsPerUnit;

/** What an amount weighs in grams. Null when that isn't clear, because a guess could be far off. */
export function weigh(food: Measured, amount: number | null, unit: Unit | null) {
  const one = unit && (gramsPerUnit[unit] ?? weighExactly(food, unit) ?? weighVolume(food, unit));
  return amount === null || !one ? null : roundGrams(exactAmount(amount) * one);
}

/** The food's measures that could be meant, for example "medium: 110 g". A cup can be chopped or sliced, and an onion small or large. */
export function describeMeasures({ weights }: Measured, unit: Unit | null) {
  const measures = Object.entries(weights).filter(([name]) => !name.includes("NLEA")); // Portions for food labels.
  const isVolume = ([name]: [string, number]) => /^(cup|tbsp|tablespoon|tsp|teaspoon|fl oz|pint|quart)\b/.test(name);
  const names = unit === null ? undefined : measureNames[unit];
  const same = names ? measures.filter(([name]) => names.some((start) => name.startsWith(start))) : [];
  const likely = same.length > 0 ? same : measures.filter((measure) => isVolume(measure) === (unit !== null && unit in millilitersPerUnit));
  return (likely.length > 0 ? likely : measures).slice(0, mostMeasures).map(([name, grams]) => `${name}: ${String(roundGrams(grams))} g`).join("; ");
}

/** Reads "150" or "12.5". Null when it can't be saved: the server has the same limits, in src/Recipes/RecipeInput.cs. */
export function parseGrams(text: string, least = 0.01, most = 100_000) {
  const grams = /^(\d+\.?\d*|\.\d+)$/.test(text.trim()) ? Number(text) : NaN;
  return grams >= least && grams <= most ? grams : null;
}
