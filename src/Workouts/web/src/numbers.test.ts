import { expect, test } from "vitest";
import { addSet, checkNumbers, describeNumbers, draftNumbers, showWeight, togglePerSet, type MovementDraft, type Numbers, type Target } from "./numbers";

const target = (changes: Partial<Target> = {}): Target => ({ reps: null, repsTo: null, seconds: null, weight: null, inKilograms: false, ...changes });

function draft(numbers?: Numbers): MovementDraft {
  const [movement] = draftNumbers({ id: "1", title: "Push A", movements: ["Dips"], updatedAtUtc: "" }, numbers ? [numbers] : []);
  return movement as MovementDraft;
}

/** What is saved for a movement whose first set has this typed in. */
function save(typed: Partial<MovementDraft["targets"][number]>, changes: Partial<MovementDraft> = {}) {
  const movement = draft();
  const checked = checkNumbers([{ ...movement, ...changes, targets: movement.targets.map((set) => ({ ...set, ...typed })) }]);
  return "errors" in checked ? Object.values(checked.errors) : checked.content[0];
}

test.each<[Numbers, string]>([
  [{ sets: 3, targets: [target({ reps: 8, weight: 135 })] }, "3 sets of 8 at 135 lb"],
  [{ sets: 3, targets: [target({ reps: 8, repsTo: 12, weight: 135 })] }, "3 sets of 8-12 at 135 lb"],
  [{ sets: null, targets: [target({ reps: 8, repsTo: 12 })] }, "8-12 reps"],
  [{ sets: 2, targets: [target({ reps: 6, repsTo: 8 }), target({ reps: 10, repsTo: 12 })] }, "6-8 reps, 10-12 reps"],
  [{ sets: 1, targets: [target({ reps: 1 })] }, "1 set of 1"],
  [{ sets: 3, targets: [] }, "3 sets"],
  [{ sets: 3, targets: [target({ weight: 62.5 })] }, "3 sets at 62.5 lb"],
  [{ sets: null, targets: [target({ reps: 1, weight: 135 })] }, "1 rep at 135 lb"],
  [{ sets: null, targets: [target({ weight: 135 })] }, "135 lb"],
  [{ sets: 3, targets: [target({ seconds: 45 })] }, "3 sets of 45 s"],
  [{ sets: null, targets: [target({ seconds: 90 })] }, "1 min 30 s"],
  [{ sets: null, targets: [target({ seconds: 1200 })] }, "20 min"],
  [{ sets: 3, targets: [target({ reps: 8, weight: 135 }), target({ reps: 6, weight: 145 }), target()] }, "8 reps at 135 lb, 6 reps at 145 lb, 1 set"],
  [{ sets: null, targets: [] }, ""],
])("describes %j", (numbers, description) => {
  expect(describeNumbers(numbers, false)).toBe(description);
});

test("shows a weight in the other unit, rounded to a tenth", () => {
  expect(describeNumbers({ sets: null, targets: [target({ weight: 135 })] }, true)).toBe("61.2 kg");
  expect(describeNumbers({ sets: null, targets: [target({ weight: 60, inKilograms: true })] }, false)).toBe("132.3 lb");
  expect(describeNumbers({ sets: null, targets: [target({ weight: 61.25, inKilograms: true })] }, true)).toBe("61.25 kg");
});

test("keeps the weight that was typed when units change back and forth", () => {
  const movement = draft({ sets: 3, targets: [target({ weight: 135 })] });
  const [set] = movement.targets as [MovementDraft["targets"][number]];

  expect(showWeight(set, true)).toBe("61.2");
  expect(showWeight(set, false)).toBe("135");
  expect(checkNumbers([movement])).toEqual({ content: [{ sets: 3, targets: [target({ weight: 135 })] }] });
  expect(showWeight({ ...set, weight: "heavy" }, true)).toBe("heavy");
});

test.each<[string, number]>([["45", 45], ["1:30", 90], ["90", 90], ["0:05", 5], ["360:00", 21_600]])("reads the time %s", (time, seconds) => {
  expect(save({ time }, { isTimed: true })).toEqual({ sets: null, targets: [target({ seconds })] });
});

test.each<[string, number]>([["135", 135], [" 62.5 ", 62.5], ["62,5", 62.5], ["9999", 9999]])("reads the weight %s", (typed, weight) => {
  expect(save({ weight: typed })).toEqual({ sets: null, targets: [target({ weight })] });
});

test.each(["0", "-5", "1.234", "10000", "1e3", "heavy"])("refuses the weight %s", (weight) => {
  expect(save({ weight })).toEqual(["Enter a weight like 135 or 62.5."]);
});

test.each(["0", "1:5", "1:60", "360:01", "a minute"])("refuses the time %s", (time) => {
  expect(save({ time }, { isTimed: true })).toEqual(["Enter seconds like 45, or minutes and seconds like 1:30."]);
});

test("refuses reps and sets that aren't whole numbers in range", () => {
  expect(save({ reps: "8.5" }, { sets: "0" })).toEqual(["Enter a whole number from 1 to 50.", "Enter a whole number from 1 to 1000."]);
  expect(save({ reps: "1001" }, { sets: "51" })).toHaveLength(2);
  expect(save({ reps: "1000" }, { sets: "50" })).toEqual({ sets: 50, targets: [target({ reps: 1000 })] });
});

test("saves a range of reps, or one number when both are the same", () => {
  expect(save({ reps: "8", repsTo: "12" })).toEqual({ sets: null, targets: [target({ reps: 8, repsTo: 12 })] });
  expect(save({ reps: "8", repsTo: "8" })).toEqual({ sets: null, targets: [target({ reps: 8 })] });
  expect(draft({ sets: 3, targets: [target({ reps: 8, repsTo: 12 })] })).toMatchObject({ targets: [{ reps: "8", repsTo: "12" }] });
});

test.each([
  ["12", "8", "Enter a number above 12, or leave this empty."],
  ["", "8", "Enter the lowest number of the range."],
  ["8", "many", "Enter a whole number from 1 to 1000."],
  ["8", "1001", "Enter a whole number from 1 to 1000."],
])("refuses reps from '%s' to '%s'", (reps, repsTo, problem) => {
  expect(save({ reps, repsTo })).toEqual([problem]);
});

test("only saves the kind of amount that is shown", () => {
  expect(save({ reps: "8", time: "nonsense" })).toEqual({ sets: null, targets: [target({ reps: 8 })] });
  expect(save({ reps: "nonsense", repsTo: "1", time: "45" }, { isTimed: true })).toEqual({ sets: null, targets: [target({ seconds: 45 })] });
});

test("saves nothing for a movement that was left empty", () => {
  expect(checkNumbers([draft()])).toEqual({ content: [{ sets: null, targets: [] }] });
});

test("gives each set its own numbers, and goes back to those of the first", () => {
  const perSet = togglePerSet(draft({ sets: 3, targets: [target({ reps: 8, weight: 135 })] }));
  expect(perSet.targets.map(({ reps, weight }) => [reps, weight])).toEqual([["8", "135"], ["8", "135"], ["8", "135"]]);
  expect(new Set(perSet.targets.map(({ key }) => key)).size).toBe(3);

  const four = addSet({ ...perSet, targets: perSet.targets.map((set, index) => ({ ...set, reps: String(8 - index) })) });
  expect(checkNumbers([four])).toMatchObject({ content: [{ sets: 4, targets: [{ reps: 8 }, { reps: 7 }, { reps: 6 }, { reps: 6 }] }] });

  const same = togglePerSet(four);
  expect(checkNumbers([same])).toEqual({ content: [{ sets: 4, targets: [target({ reps: 8, weight: 135 })] }] });
});

test("starts with one set when the number of sets isn't known", () => {
  expect(togglePerSet(draft()).targets).toHaveLength(1);
});

test("doesn't count a set that was opened for each set but left empty", () => {
  const perSet = togglePerSet(draft());
  const nothing = { content: [{ sets: null, targets: [] }] };
  expect(checkNumbers([perSet])).toEqual(nothing);
  expect(checkNumbers([{ ...perSet, isTimed: true }])).toEqual(nothing);

  const same = togglePerSet(perSet);
  expect(same.sets).toBe("");
  expect(checkNumbers([same])).toEqual(nothing);
});

test("counts empty sets that someone asked for", () => {
  expect(checkNumbers([togglePerSet({ ...draft(), sets: "1" })])).toEqual({ content: [{ sets: 1, targets: [] }] });
  expect(checkNumbers([togglePerSet({ ...draft(), sets: "3" })])).toEqual({ content: [{ sets: 3, targets: [] }] });
  expect(checkNumbers([addSet(togglePerSet(draft()))])).toEqual({ content: [{ sets: 2, targets: [] }] });
});

test("counts a single set that has its own numbers", () => {
  expect(save({ weight: "135" }, { isPerSet: true })).toEqual({ sets: 1, targets: [target({ weight: 135 })] });
});

test("opens saved numbers the way they were filled in", () => {
  expect(draft({ sets: 2, targets: [target({ seconds: 90 }), target()] })).toMatchObject({ isTimed: true, isPerSet: true, targets: [{ time: "1:30" }, { time: "" }] });
  expect(draft({ sets: 3, targets: [target({ reps: 8 })] })).toMatchObject({ sets: "3", isTimed: false, isPerSet: false, targets: [{ reps: "8" }] });
});
