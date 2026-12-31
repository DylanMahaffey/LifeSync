import { expect, test } from "vitest";
import { addDays, countDays, describeDate, writeDate } from "./dates";
import { checkSets, describeNext, describeSets, draftLogged, draftPlanned, isTimed, planSwap, suggestSet } from "./logging";
import { noNumbers, type Numbers, type Target } from "./numbers";
import { myProgram } from "./testApp";
import { planWorkout } from "./workouts";

const target = (changes: Partial<Target> = {}): Target => ({ reps: null, repsTo: null, seconds: null, weight: null, inKilograms: false, ...changes });
const planned = (plan: Numbers) => draftPlanned({ name: "Dips", plan, sets: [] });

test("suggests the plan first, with the lowest number of a range, and then what was done last", () => {
  const plan = { sets: 3, targets: [target({ reps: 8, repsTo: 12, weight: 135 })] };
  expect(suggestSet(plan, [])).toEqual(target({ reps: 8, weight: 135 }));
  expect(suggestSet(plan, [target({ reps: 11, weight: 140 })])).toEqual(target({ reps: 11, weight: 140 }));
  expect(suggestSet(noNumbers, [])).toEqual(target());
});

test("suggests each set's own numbers, and the last ones for an extra set", () => {
  const plan = { sets: 2, targets: [target({ reps: 8, weight: 135 }), target({ reps: 6, weight: 145 })] };
  const [first, second] = plan.targets as [Target, Target];
  expect(suggestSet(plan, [target({ reps: 7, weight: 135 })])).toEqual(second);
  expect(suggestSet(plan, [first, target({ reps: 5, weight: 145 })])).toEqual(target({ reps: 5, weight: 145 }));
});

test("fills in what the plan leaves out from the last time, but not over what was just done", () => {
  const last = [target({ seconds: 60, weight: 20, inKilograms: true }), target({ seconds: 45 })];
  expect(suggestSet(noNumbers, [], last)).toEqual(last[0]);
  expect(isTimed({ name: "Plank", plan: noNumbers, sets: [] }, last)).toBe(true);
  expect(suggestSet(noNumbers, [target({ seconds: 30 })], last)).toEqual(target({ seconds: 30 }));

  const each = { sets: 2, targets: [target({ reps: 8, weight: 135 }), target({ reps: 6 })] };
  expect(suggestSet(each, [target({ reps: 8, weight: 135 })], last)).toEqual(target({ reps: 6 }));
});

test.each<[string, Numbers, number, string]>([
  ["a range", { sets: 3, targets: [target({ reps: 8, repsTo: 12, weight: 135 })] }, 1, "Set 2 of 3: aim for 8-12 reps at 135 lb"],
  ["each set's own numbers", { sets: 2, targets: [target({ reps: 8, weight: 135 }), target({ reps: 1, weight: 145 })] }, 1, "Set 2 of 2: aim for 1 rep at 145 lb"],
  ["a set of its own without numbers", { sets: 2, targets: [target({ reps: 8 }), target()] }, 1, "Set 2 of 2"],
  ["a time", { sets: 3, targets: [target({ seconds: 90 })] }, 0, "Set 1 of 3: aim for 1 min 30 s"],
  ["a weight in the other unit", { sets: 1, targets: [target({ reps: 5, weight: 100, inKilograms: true })] }, 0, "Set 1 of 1: aim for 5 reps at 220.5 lb"],
  ["only the sets", { sets: 3, targets: [] }, 0, "Set 1 of 3"],
  ["only the reps", { sets: null, targets: [target({ reps: 8 })] }, 4, "Set 5: aim for 8 reps"],
  ["only the weight", { sets: null, targets: [target({ weight: 135 })] }, 0, "Set 1: aim for 135 lb"],
  ["nothing", noNumbers, 2, "No sets or reps planned"],
  ["fewer sets", { sets: 3, targets: [target({ reps: 8 })] }, 3, "Extra set, set 4"],
])("says what to do next when the plan has %s", (_, plan, done, text) => {
  expect(describeNext(plan, done, false)).toBe(text);
});

test("plans the sets that are left for a swap, without weights", () => {
  const done = target({ reps: 8, weight: 135 });
  const each = { sets: 3, targets: [done, target({ reps: 6, weight: 145 }), target({ reps: 4, weight: 155 })] };
  const swap = (plan: Numbers, count: number) => planSwap({ name: "Dips", plan, sets: Array.from({ length: count }, () => done) });
  expect(swap(each, 0)).toEqual({ sets: 3, targets: [target({ reps: 8 }), target({ reps: 6 }), target({ reps: 4 })] });
  expect(swap(each, 1)).toEqual({ sets: 2, targets: [target({ reps: 6 }), target({ reps: 4 })] });
  expect(swap(each, 3)).toEqual({ sets: 1, targets: [] });
  expect(swap({ sets: 3, targets: [done] }, 2)).toEqual({ sets: 1, targets: [target({ reps: 8 })] });
  expect(swap(noNumbers, 2)).toEqual(noNumbers);
});

test("takes the numbers of a template from the last day that has it", () => {
  const numbers = (sets: number) => [{ sets, targets: [] }];
  const rest = { dayId: "", numbers: [] };
  const push = (sets: number) => ({ dayId: "a", numbers: numbers(sets) });
  const program = {
    ...myProgram,
    days: [{ id: "a", title: "Push A", movements: ["Dips"], updatedAtUtc: "" }, { id: "b", title: "Pull A", movements: ["Rowing"], updatedAtUtc: "" }],
    start: "2026-12-14",
    weeks: [{ id: "w1", days: [push(1), rest, push(3), rest, rest, rest, rest] }, { id: "w2", days: [rest, push(5), rest, rest, rest, rest, rest] }],
  };
  const setsOn = (date: string) => planWorkout(program, "a", date)?.movements[0]?.plan.sets;
  expect(["2026-12-14", "2026-12-15", "2026-12-16", "2026-12-21", "2026-12-22"].map(setsOn)).toEqual([1, 1, 3, 3, 5]);
  expect(["2026-12-28", "2026-12-13", "2026-12-07"].map(setsOn)).toEqual([1, 5, 3]); // Before and after both weeks.
  expect(planWorkout({ ...program, start: "2026-12-15" }, "a", "2026-12-14")?.movements[0]?.plan.sets).toBe(5); // The day before the start.
  expect(planWorkout(program, "b", "2026-12-14")?.movements).toEqual([{ name: "Rowing", plan: noNumbers, sets: [] }]);
  expect(planWorkout(program, "", "2026-12-15")).toBeNull(); // A rest day.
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
  ["nothing", noNumbers, 1],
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
  const draft = draftLogged({ name: "Dips", plan: noNumbers, sets: [target({ reps: 8 }), target({ weight: 135 })] });
  const [, second] = draft.targets;
  expect(checkSets([draft])).toEqual({ errors: { [`reps-${second?.key ?? ""}`]: "Enter how many reps you did." } });
  expect(checkSets([{ ...draft, isTimed: true }])).toMatchObject({ errors: { [`time-${second?.key ?? ""}`]: "Enter how long you did it." } });
});

test("names every problem at once", () => {
  const draft = draftLogged({ name: "Dips", plan: noNumbers, sets: [target({ reps: 8 }), target()] });
  const [first, second] = draft.targets as [typeof draft.targets[number], typeof draft.targets[number]];
  expect(checkSets([{ ...draft, targets: [{ ...first, reps: "many" }, second] }])).toEqual({ errors: {
    [`reps-${first.key}`]: "Enter a whole number from 1 to 1000.",
    [`reps-${second.key}`]: "Enter how many reps you did.",
  } });
});

test("accepts a movement that was skipped", () => {
  expect(checkSets([draftLogged({ name: "Dips", plan: noNumbers, sets: [] })])).toEqual({ content: [[]] });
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
  expect(["2026-12-28", "2027-01-03"].map((date) => countDays("2026-12-28", date))).toEqual([0, 6]);
  expect(countDays("2026-12-28", "2026-12-20")).toBe(-8);
  expect(countDays("2026-01-05", "2026-11-09")).toBe(308); // The clocks change twice in between in many places.
  expect([addDays("2026-12-28", 7), addDays("2026-03-01", -1)]).toEqual(["2027-01-04", "2026-02-28"]);
  expect(describeDate("2026-12-28")).toBe("Monday, December 28, 2026");
});
