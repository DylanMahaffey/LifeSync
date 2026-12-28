import { expect, test } from "vitest";
import listed from "./movements.json";
import { knownMovements, suggestMovements } from "./movements";

test("lists each movement once, including stretches", () => {
  expect(listed).toHaveLength(897);
  expect(new Set(listed.map((name) => name.toLowerCase())).size).toBe(897);
  expect(listed).toContain("Hamstring Stretch");
  expect(listed.every((name) => name.length <= 100)).toBe(true);
});

test("suggests the person's own movements first, spelled their way", () => {
  const known = knownMovements(["Zercher carry", "pushups"]);

  expect(known.slice(0, 2)).toEqual(["pushups", "Zercher carry"]);
  expect(known).not.toContain("Pushups");
  expect(known).toHaveLength(898);
});

test.each(["pushups", "Push-Up", "push up", "up push "])("finds every way to write a push-up for %s", (typed) => {
  expect(suggestMovements(typed, ["Pushups", "Clock Push-Up", "Push Up Hold", "Squat"])).toEqual(["Pushups", "Clock Push-Up", "Push Up Hold"].filter((name) => name !== typed));
});

test("doesn't suggest what is already typed, or more than a list can show", () => {
  expect(suggestMovements("Squat", ["Squat", "Front Squat"])).toEqual(["Front Squat"]);
  expect(suggestMovements("e", listed)).toHaveLength(50);
});
