import { expect, test } from "vitest";
import { distinct } from "./text";

test("sorts texts, and keeps the first of those that look the same", () => {
  expect(distinct(["Salt", "flour", "crème fraîche", "Flour", "Creme fraiche", "Eggs"])).toEqual(["crème fraîche", "Eggs", "flour", "Salt"]);
});
