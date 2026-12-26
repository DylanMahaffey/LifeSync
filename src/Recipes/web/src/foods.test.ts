import { expect, test } from "vitest";
import { describeMeasures, parseGrams, weigh, type Food } from "./foods";

const food = (weights: Food["weights"]): Food => ({ id: 1, name: "x", calories: 1, protein: 1, carbs: 1, fat: 1, weights });
const garlic = food({ cup: 136, tsp: 2.8, clove: 3, cloves: 3 });
const flour = food({ cup: 125 });
const oil = food({ tablespoon: 13.5, cup: 216, tsp: 4.5 });
const onion = food({ "cup, chopped": 160, "cup, sliced": 115, "tbsp chopped": 10, large: 150, "NLEA serving": 148, "medium (2-1/2\" dia)": 110, small: 70 });
const pepper = food({ "tsp, ground": 2.3, "tsp, whole": 2.9 });

test.each([
  ["a weight", onion, 2, "pound", 907.2],
  ["a weight", onion, 150, "gram", 150],
  ["the food's own measure", garlic, 2, "clove", 6],
  ["a third that is saved as 0.333", flour, 0.333, "cup", 41.7],
  ["a smaller volume", flour, 1, "tablespoon", 7.8],
  ["the other name of a measure", oil, 2, "tablespoon", 27],
  ["the closest volume", oil, 0.5, "pint", 216],
  ["a small amount", garlic, 0.125, "teaspoon", 0.35],
  ["a volume that is chopped or sliced", onion, 1, "cup", null],
  ["a volume that is ground or whole", pepper, 1, "teaspoon", null],
  ["something counted", onion, 1, null, null],
  ["a measure that the food doesn't have", flour, 1, "clove", null],
  ["no amount", flour, null, "cup", null],
] as const)("weighs %s", (_, weighed, amount, unit, grams) => {
  expect(weigh(weighed, amount, unit)).toBe(grams);
});

test.each([
  ["cup", "cup, chopped: 160 g; cup, sliced: 115 g"],
  [null, "large: 150 g; medium (2-1/2\" dia): 110 g; small: 70 g"],
  ["package", "large: 150 g; medium (2-1/2\" dia): 110 g; small: 70 g"],
  ["liter", "cup, chopped: 160 g; cup, sliced: 115 g; tbsp chopped: 10 g"],
] as const)("describes the measures that %s could mean", (unit, text) => {
  expect(describeMeasures(onion, unit)).toBe(text);
});

test("describes other measures when none are likely, and nothing when there are none", () => {
  expect(describeMeasures(flour, null)).toBe("cup: 125 g");
  expect(describeMeasures(food({}), "cup")).toBe("");
});

test.each([["150", 150], [" 12.5 ", 12.5], ["0", null], ["0.001", null], ["100001", null], ["", null], ["1/2", null]])("reads %j grams", (text, grams) => {
  expect(parseGrams(text)).toBe(grams);
});
