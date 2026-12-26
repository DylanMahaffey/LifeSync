import { units, type Ingredient } from "./recipes";

export const fractions = [[1, 8], [1, 4], [1, 3], [3, 8], [1, 2], [5, 8], [2, 3], [3, 4], [7, 8]] as const;

/** Rounds an amount to what is saved. */
export const roundToSaved = (amount: number) => Math.round(amount * 1000) / 1000;

/** Reads "2", "1.5", "1/2", "1 1/2" or "1½". Null when it isn't an amount that can be saved. */
export function parseAmount(text: string) {
  // Turns ½ into 1/2, apart from any number in front of it.
  const plain = text.replace(/[¼-¾⅐-⅞]/g, " $&").normalize("NFKC").replaceAll("⁄", "/").trim();
  const match = /^(?:(\d*\.?\d+)|(?:(\d+)\s+)?(\d+)\/(\d+))$/.exec(plain);
  if (!match) {
    return null;
  }

  const [, decimal, whole = "0", top, bottom] = match;
  const amount = decimal === undefined ? Number(whole) + Number(top) / Number(bottom) : Number(decimal);
  const rounded = roundToSaved(amount);
  return rounded > 0 && rounded < 100_000 ? rounded : null;
}

/** Reads how many people a recipe serves. Null when it isn't a whole number that can be saved. */
export function parseServings(text: string) {
  const servings = Number(text);
  return Number.isInteger(servings) && servings >= 1 && servings <= 1000 ? servings : null;
}

/** Finds the fraction that was meant, because 1/3 is saved as 0.333. */
function findFraction(amount: number) {
  const whole = Math.floor(amount);
  const thousandths = Math.round((amount - whole) * 1000);
  return { whole, fraction: fractions.find(([top, bottom]) => Math.round((top / bottom) * 1000) === thousandths) };
}

/** The amount to calculate with, so that three times 1/3 is 1 and not 0.999. */
export function exactAmount(amount: number) {
  const { whole, fraction } = findFraction(amount);
  return fraction ? whole + fraction[0] / fraction[1] : amount;
}

/** Writes 1.5 as "1 1/2", the way recipes do. Reading it again gives the same amount. */
export function formatAmount(amount: number) {
  const { whole, fraction } = findFraction(amount);
  if (!fraction) {
    return String(amount);
  }

  return `${whole === 0 ? "" : `${String(whole)} `}${fraction.join("/")}`;
}

/** An ingredient whose amount can be too small to measure after scaling. */
export type ShownIngredient = Ingredient & { lessThan?: boolean };

/** What to write in front of an ingredient's name, and after it. */
export function describeAround({ amount, unit, amountText, toTaste, optional, lessThan = false }: ShownIngredient) {
  const unitName = unit && units[unit][amount !== null && amount > 1 ? 1 : 0];
  const exact = [lessThan && "less than", amount !== null && formatAmount(amount), unitName].filter(Boolean);
  const inWords = toTaste ? "to taste" : amountText;
  return { before: exact.map((part) => `${String(part)} `).join(""), after: `${inWords ? `, ${inWords}` : ""}${optional ? " (optional)" : ""}` };
}

/** For example "1 1/2 cups flour", "salt, to taste" or "basil, a handful (optional)". */
export function describeIngredient(ingredient: ShownIngredient) {
  const { before, after } = describeAround(ingredient);
  return `${before}${ingredient.name}${after}`;
}
