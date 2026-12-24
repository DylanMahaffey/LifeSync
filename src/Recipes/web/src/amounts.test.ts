import { expect, test } from "vitest";
import { describeIngredient, parseAmount } from "./amounts";

test.each([
  ["2", 2],
  ["1.5", 1.5],
  [".25", 0.25],
  ["1/2", 0.5],
  [" 1 1/2 ", 1.5],
  ["1½", 1.5],
  ["⅓", 0.333],
])("reads the amount %s", (text, amount) => {
  expect(parseAmount(text)).toBe(amount);
});

test.each(["some", "-1", "0", "0.0001", "1/0", "0/0", "1,5", "1 2", "100000", "1/2/3", "1e3"])("refuses the amount %s", (text) => {
  expect(parseAmount(text)).toBeNull();
});

test.each([
  [1.5, "cup", "flour", "1 1/2 cups flour"],
  [0.333, "cup", "milk", "1/3 cup milk"],
  [1, "pound", "beef", "1 pound beef"],
  [500, "gram", "chicken", "500 g chicken"],
  [1.3, "liter", "stock", "1.3 liters stock"],
  [3, null, "eggs", "3 eggs"],
  [null, "pinch", "salt", "pinch salt"],
  [null, null, "pepper", "pepper"],
] as const)("describes %s %s %s", (amount, unit, name, text) => {
  expect(describeIngredient({ amount, unit, name, amountText: null, toTaste: false, optional: false })).toBe(text);
});

test.each([
  [{ toTaste: true }, "basil, to taste"],
  [{ amountText: "a handful" }, "basil, a handful"],
  [{ amountText: "a handful", optional: true }, "basil, a handful (optional)"],
])("describes basil with %o", (options, text) => {
  const basil = { amount: null, unit: null, amountText: null, toTaste: false, optional: false, name: "basil" };
  expect(describeIngredient({ ...basil, ...options })).toBe(text);
});
