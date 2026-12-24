import { units, type Ingredient } from "./recipes";

const fractions = [[1, 8], [1, 4], [1, 3], [3, 8], [1, 2], [5, 8], [2, 3], [3, 4], [7, 8]] as const;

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
  const rounded = Math.round(amount * 1000) / 1000;
  return rounded > 0 && rounded < 100_000 ? rounded : null;
}

/** Writes 1.5 as "1 1/2", the way recipes do. Reading it again gives the same amount. */
export function formatAmount(amount: number) {
  const whole = Math.floor(amount);
  const thousandths = Math.round((amount - whole) * 1000);
  const fraction = fractions.find(([top, bottom]) => Math.round((top / bottom) * 1000) === thousandths);
  if (!fraction) {
    return String(amount);
  }

  return `${whole === 0 ? "" : `${String(whole)} `}${fraction.join("/")}`;
}

/** For example "1 1/2 cups flour", "salt, to taste" or "basil, a handful (optional)". */
export function describeIngredient({ amount, unit, amountText, toTaste, optional, name }: Ingredient) {
  const unitName = unit && units[unit][amount !== null && amount > 1 ? 1 : 0];
  const exact = [amount !== null && formatAmount(amount), unitName, name].filter(Boolean).join(" ");
  const inWords = toTaste ? "to taste" : amountText;
  return `${exact}${inWords ? `, ${inWords}` : ""}${optional ? " (optional)" : ""}`;
}
