import { expect, test } from "vitest";
import { describeIngredient } from "./amounts";
import type { Ingredient } from "./recipes";
import { byPeople, canScale, describeScale, findScale, readScale, savedAmount, scaleIngredients, writeScale, type ScalableRecipe } from "./scaling";

const ingredient = (amount: number | null, unit: Ingredient["unit"], name: string, others: Partial<Ingredient> = {}): Ingredient =>
  ({ amount, unit, amountText: null, toTaste: false, optional: false, name, food: null, linkedRecipeId: null, ...others });

const recipe: ScalableRecipe = {
  id: "1", username: "ada", slug: "pie", title: "Pie", description: null, tags: [],
  servings: 4, macros: null, macrosWithOptional: [], macrosProblem: null, foods: [], linkedRecipes: [], usedIn: [], steps: [], updatedAtUtc: "",
  ingredients: [ingredient(500, "gram", "chicken"), ingredient(null, null, "salt", { toTaste: true }), ingredient(0.333, "cup", "milk")],
};

/** What the ingredients of a recipe for 4 become. */
function scaled(ingredients: Ingredient[], by: string, amount: string) {
  const changed = { ...recipe, ingredients };
  const scale = findScale(changed, by, amount);
  return scale && scaleIngredients(changed, scale).map((each) => describeIngredient(each));
}

test.each([
  [2, "cup", "6", "3 cups x"],
  [0.333, "cup", "12", "1 cup x"], // Not 0.999.
  [0.667, "cup", "6", "1 cup x"],
  [1, "cup", "5", "1 1/4 cups x"],
  [1, "teaspoon", "3", "3/4 teaspoon x"],
  [2.9, "cup", "8", "5 3/4 cups x"],
  [3.99, "cup", "8", "8 cups x"],
  [3, null, "2", "1 1/2 x"],
  [0.25, "teaspoon", "2", "1/8 teaspoon x"],
  [0.25, "teaspoon", "1", "less than 1/8 teaspoon x"],
  [500, "gram", "3", "375 g x"],
  [100, "gram", "7", "175 g x"],
  [5, "gram", "3", "3.8 g x"],
  [39.9, "milliliter", "1", "10 ml x"],
  [0.2, "gram", "1", "less than 0.1 g x"],
  [1.3, "liter", "3", "0.98 liter x"],
  [0.4, "kilogram", "1", "0.1 kg x"], // Not "less than 1/8".
  [0.02, "kilogram", "1", "less than 0.01 kg x"],
  [1.3, "cup", "4", "1.3 cups x"], // As saved.
  [99999, "gram", "1000", "24999750 g x"],
] as const)("scales %d %s for 4 people to %s", (amount, unit, people, text) => {
  expect(scaled([ingredient(amount, unit, "x")], byPeople, people)).toEqual([text]);
});

test("scales the rest by what there is of one ingredient", () => {
  expect(scaled(recipe.ingredients, "ingredient-1", "750")).toEqual(["750 g chicken", "salt, to taste", "1/2 cup milk"]);
  expect(scaled(recipe.ingredients, "ingredient-3", " 1 ")).toEqual(["1500 g chicken", "salt, to taste", "1 cup milk"]);
  expect(scaled(recipe.ingredients, "ingredient-1", "123.4")?.[0]).toBe("123.4 g chicken"); // What was typed isn't rounded.
});

test("leaves amounts alone that aren't exact", () => {
  const others = [ingredient(null, "pinch", "salt"), ingredient(null, null, "basil", { amountText: "a handful", optional: true })];
  expect(scaled(others, byPeople, "8")).toEqual(["pinch salt", "basil, a handful (optional)"]);
});

test.each([
  [byPeople, ""], [byPeople, "0"], [byPeople, "-2"], [byPeople, "2.5"], [byPeople, "1001"], [byPeople, "many"],
  ["ingredient-1", ""], ["ingredient-1", "0"], ["ingredient-1", "-1"], ["ingredient-1", "1/0"], ["ingredient-1", "100000"], ["ingredient-1", "<b>"],
  ["ingredient-2", "3"], // To taste.
  ["ingredient-0", "3"], ["ingredient-4", "3"], ["ingredient-01", "3"], ["1", "3"], ["", "3"], ["toString", "3"],
])("refuses to scale by %j to %j", (by, amount) => {
  expect(findScale(recipe, by, amount)).toBeNull();
});

test("needs the number of servings and an exact amount", () => {
  expect(canScale(recipe)).toBe(true);
  expect(canScale({ ...recipe, servings: null })).toBe(false);
  expect(canScale({ ...recipe, ingredients: [ingredient(null, "pinch", "salt")] })).toBe(false);
});

test("keeps a scale in the address", () => {
  expect(writeScale(byPeople, " 6 ")).toBe("?by=people&amount=6");
  expect(readScale(recipe, new URLSearchParams(writeScale("ingredient-3", "1 1/2")))).toEqual(findScale(recipe, "ingredient-3", "1 1/2"));
  expect(readScale(recipe, new URLSearchParams())).toBeNull();
});

test.each([
  [byPeople, "6", "6 people"],
  [byPeople, "1", "1 person"],
  ["ingredient-1", "750", "750 g chicken, enough for 6 people"],
  ["ingredient-1", "700", "700 g chicken, enough for about 6 people"],
  ["ingredient-1", "130", "130 g chicken, enough for about 1 person"],
  ["ingredient-1", "50", "50 g chicken, enough for less than 1 person"],
])("describes scaling by %s to %s", (by, amount, text) => {
  const scale = findScale(recipe, by, amount);
  expect(scale && describeScale(recipe, scale)).toBe(text);
});

test("starts from the amount in the recipe", () => {
  expect([byPeople, "ingredient-1", "ingredient-3"].map((by) => savedAmount(recipe, by))).toEqual(["4", "500", "1/3"]);
});
