/** What one serving contains. */
export interface Macros {
  calories: number;
  protein: number;
  carbs: number;
  fat: number;
}

/** How each is shown, in order. Everything but the calories is in grams. */
export const macroNames: Record<keyof Macros, string> = { calories: "Calories", protein: "Protein", carbs: "Carbs", fat: "Fat" };

export const macroKeys = Object.keys(macroNames) as (keyof Macros)[];

export const isGrams = (macro: keyof Macros) => macro !== "calories";

/** For example "320 calories, 12.5 g protein, 40 g carbs, 0 g fat". */
export const describeMacros = (macros: Macros) =>
  macroKeys.map((macro) => `${String(macros[macro])}${isGrams(macro) ? " g" : ""} ${macroNames[macro].toLowerCase()}`).join(", ");

/** Reads "320" or "12.5". Null when it can't be saved: the server has the same limits, in src/Recipes/RecipeInput.cs. */
export function parseMacro(macro: keyof Macros, text: string) {
  const amount = /^(\d+\.?\d*|\.\d+)$/.test(text.trim()) ? Number(text) : NaN;
  const fits = isGrams(macro) ? amount <= 1000 : Number.isInteger(amount) && amount <= 10_000;
  return fits ? amount : null;
}
