import { expect, test } from "vitest";
import { parseMacro } from "./macros";

test.each([["0", 0], [" 12.5 ", 12.5], [".5", 0.5], ["1000", 1000], ["1000.1", null], ["", null], ["-1", null], ["1e2", null], ["some", null]])("reads %j grams", (text, grams) => {
  expect(parseMacro("protein", text)).toBe(grams);
});

test.each([["0", 0], ["10000", 10_000], ["10001", null], ["320.5", null], ["", null]])("reads %j calories", (text, calories) => {
  expect(parseMacro("calories", text)).toBe(calories);
});
