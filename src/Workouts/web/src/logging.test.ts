import { expect, test } from "vitest";
import { checkSets, describeSets, draftLogged, draftPlanned, suggestSet } from "./logging";
import type { Numbers, Target } from "./numbers";
import { describeDate, weekdayOf, writeDate } from "./workouts";

const target = (changes: Partial<Target> = {}): Target => ({ reps: null, repsTo: null, seconds: null, weight: null, inKilograms: false, ...changes });
const planned = (plan: Numbers) => draftPlanned({ name: "Dips", plan, sets: [] });
const nothing: Numbers = { sets: null, targets: [] };

test("suggests the plan first, with the lowest number of a range, and then what was done last", () => {
  const plan = { sets: 3, targets: [target({ reps: 8, repsTo: 12, weight: 135 })] };
  expect(suggestSet(plan, [])).toEqual(target({ reps: 8, weight: 135 }));
  expect(suggestSet(plan, [target({ reps: 11, weight: 140 })])).toEqual(target({ reps: 11, weight: 140 }));
  expect(suggestSet(nothing, [])).toEqual(target());
});

test("suggests each set's own numbers, and the last ones for an extra set", () => {
  const plan = { sets: 2, targets: [target({ reps: 8, weight: 135 }), target({ reps: 6, weight: 145 })] };
  const [first, second] = plan.targets as [Target, Target];
  expect(suggestSet(plan, [target({ reps: 7, weight: 135 })])).toEqual(second);
  expect(suggestSet(plan, [first, target({ reps: 5, weight: 145 })])).toEqual(target({ reps: 5, weight: 145 }));
});

test("fills in a finished workout as it was planned", () => {
  const set = target({ reps: 8, weight: 135 });
  const draft = planned({ sets: 3, targets: [set] });
  expect(draft.isOpen).toBe(false);
  expect(checkSets([draft])).toEqual({ content: [[set, set, set]] });

  const each = [target({ seconds: 60 }), target({ seconds: 45 })];
  const timed = planned({ sets: 2, targets: each });
  expect(timed).toMatchObject({ isOpen: false, isTimed: true });
  expect(checkSets([timed])).toEqual({ content: [each] });
});

test.each<[string, Numbers, number]>([
  ["nothing", nothing, 1],
  ["only the sets", { sets: 3, targets: [] }, 3],
  ["no number of sets", { sets: null, targets: [target({ reps: 8 })] }, 1],
  ["a range", { sets: 2, targets: [target({ reps: 8, repsTo: 12 })] }, 2],
  ["a set without reps", { sets: 2, targets: [target({ reps: 8 }), target({ weight: 135 })] }, 2],
])("shows the fields when the plan says %s", (_, plan, sets) => {
  const draft = planned(plan);
  expect(draft.isOpen).toBe(true);
  expect(draft.targets).toHaveLength(sets);
});

test("needs reps or a time for each set, but no weight", () => {
  const draft = draftLogged({ name: "Dips", plan: nothing, sets: [target({ reps: 8 }), target({ weight: 135 })] });
  const [, second] = draft.targets;
  expect(checkSets([draft])).toEqual({ errors: { [`reps-${second?.key ?? ""}`]: "Enter how many reps you did." } });
  expect(checkSets([{ ...draft, isTimed: true }])).toMatchObject({ errors: { [`time-${second?.key ?? ""}`]: "Enter how long you did it." } });
});

test("names every problem at once", () => {
  const draft = draftLogged({ name: "Dips", plan: nothing, sets: [target({ reps: 8 }), target()] });
  const [first, second] = draft.targets as [typeof draft.targets[number], typeof draft.targets[number]];
  expect(checkSets([{ ...draft, targets: [{ ...first, reps: "many" }, second] }])).toEqual({ errors: {
    [`reps-${first.key}`]: "Enter a whole number from 1 to 1000.",
    [`reps-${second.key}`]: "Enter how many reps you did.",
  } });
});

test("accepts a movement that was skipped", () => {
  expect(checkSets([draftLogged({ name: "Dips", plan: nothing, sets: [] })])).toEqual({ content: [[]] });
});

test.each<[Target[], string]>([
  [[], "Not done"],
  [[target({ reps: 8, weight: 135 })], "1 set of 8 at 135 lb"],
  [[target({ reps: 8 }), target({ reps: 8 })], "2 sets of 8"],
  [[target({ reps: 8, weight: 135 }), target({ reps: 7, weight: 135 })], "8 reps at 135 lb, 7 reps at 135 lb"],
])("describes %j", (sets, description) => {
  expect(describeSets(sets, false)).toBe(description);
});

test("reads and writes dates where the person is", () => {
  expect(writeDate(new Date(2026, 0, 5, 23, 59))).toBe("2026-01-05");
  expect(["2026-12-28", "2027-01-03"].map(weekdayOf)).toEqual([0, 6]);
  expect(describeDate("2026-12-28")).toBe("Monday, December 28, 2026");
});
