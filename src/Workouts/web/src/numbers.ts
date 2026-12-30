import { newRow, type Row } from "@lifesync/shared/rows";
import type { Errors } from "@lifesync/shared/useForm";
import type { Day } from "./days";

/** What to do in a set. The limits are the same as in src/Workouts/NumbersInput.cs. Change both together. */
export interface Target {
  /** The lowest number, when it is a range. */
  reps: number | null;
  /** The highest number of a range such as 8 to 12. Null when there is only one number. */
  repsTo: number | null;
  seconds: number | null;
  /** In the unit that it was typed in. */
  weight: number | null;
  inKilograms: boolean;
}

/** The sets of one movement. */
export interface Numbers {
  sets: number | null;
  /** None, one that counts for every set, or else one for each set. */
  targets: Target[];
}

export const mostSets = 50;

/** For a movement that nothing is planned for. */
export const noNumbers: Numbers = { sets: null, targets: [] };

export const unitOf = (usesKilograms: boolean) => (usesKilograms ? "kg" : "lb");

const kilogramsPerPound = 0.45359237;

/** The exact weight in the unit that is asked for, for checking limits and calculating. */
export const convertExactly = (weight: number, fromKilograms: boolean, toKilograms: boolean) =>
  fromKilograms === toKilograms ? weight : toKilograms ? weight * kilogramsPerPound : weight / kilogramsPerPound;

export const roundToTenth = (number: number) => Math.round(number * 10) / 10;

/** A weight in the unit that is asked for. Only one that was typed in the other unit is rounded, to a tenth. */
export const convertWeight = (weight: number, fromKilograms: boolean, toKilograms: boolean) =>
  fromKilograms === toKilograms ? weight : roundToTenth(convertExactly(weight, fromKilograms, toKilograms));

/** Reads a whole number, or null if it isn't one from 1 to the most. */
function parseCount(typed: string, most: number) {
  const count = /^\d+$/.test(typed.trim()) ? Number(typed) : 0;
  return count >= 1 && count <= most ? count : null;
}

/** Reads a weight such as 135, 62.5 or 62,5. Null if it isn't one. */
export function parseWeight(typed: string) {
  const weight = /^\d+([.,]\d{1,2})?$/.test(typed.trim()) ? Number(typed.replace(",", ".")) : 0;
  return weight > 0 && weight <= 9999 ? weight : null;
}

/** Reads seconds, or minutes and seconds such as 1:30. Null if it isn't a time of at most 6 hours. */
function parseTime(typed: string) {
  const [, first, last] = /^(\d+)(?::([0-5]\d))?$/.exec(typed.trim()) ?? [];
  const seconds = last === undefined ? Number(first) : Number(first) * 60 + Number(last);
  return seconds >= 1 && seconds <= 21_600 ? seconds : null;
}

const writeTime = (seconds: number) =>
  (seconds < 60 ? String(seconds) : `${String(Math.floor(seconds / 60))}:${String(seconds % 60).padStart(2, "0")}`);

/** A set as it is being typed. */
export interface TargetDraft {
  reps: string;
  repsTo: string;
  time: string;
  weight: string;
  inKilograms: boolean;
}

/** The numbers of a movement as they are being typed. */
export type MovementDraft = Row<{
  name: string;
  sets: string;
  /** Whether time is asked for, and not reps. */
  isTimed: boolean;
  /** Whether each set has its own numbers. Their count is then the number of sets. */
  isPerSet: boolean;
  targets: Row<TargetDraft>[];
}>;

/** Whether the sets are counted in time, and not in reps. */
export const isTimedPlan = (numbers: Numbers | undefined) => numbers?.targets.some(({ seconds }) => seconds !== null) ?? false;

const newTarget = (): Row<TargetDraft> => newRow({ reps: "", repsTo: "", time: "", weight: "", inKilograms: false });

const text = (value: number | null) => String(value ?? "");

export const draftSet = ({ reps, repsTo, seconds, weight, inKilograms }: Target): Row<TargetDraft> =>
  newRow({ reps: text(reps), repsTo: text(repsTo), time: seconds === null ? "" : writeTime(seconds), weight: text(weight), inKilograms });

export const draftNumbers = ({ movements }: Day, numbers: Numbers[]): MovementDraft[] => movements.map((name, index) => {
  const { sets, targets } = numbers[index] ?? noNumbers;
  return newRow({
    name,
    sets: text(sets),
    isTimed: isTimedPlan({ sets, targets }),
    isPerSet: targets.length > 1,
    targets: targets.length > 0 ? targets.map(draftSet) : [newTarget()],
  });
});

/** What a weight field shows. What can't be read stays as it was typed. */
export function showWeight({ weight, inKilograms }: Pick<TargetDraft, "weight" | "inKilograms">, usesKilograms: boolean) {
  const parsed = parseWeight(weight);
  return parsed === null || inKilograms === usesKilograms ? weight : String(convertWeight(parsed, inKilograms, usesKilograms));
}

/** Another set with the same numbers as the last one, which is what most people start from. */
export const addSet = (movement: MovementDraft): MovementDraft =>
  ({ ...movement, targets: [...movement.targets, newRow(movement.targets.at(-1) ?? newTarget())] });

/** The number of sets that have their own numbers. A single empty one doesn't count, unless a number of sets was typed. */
function countOwnSets({ sets, isTimed, targets }: MovementDraft) {
  const isUntouched = targets.length === 1 && [sets, ...targets.flatMap(({ reps, repsTo, time, weight }) =>
    (isTimed ? [time, weight] : [reps, repsTo, weight]))].every((typed) => typed.trim() === "");
  return isUntouched ? null : targets.length;
}

/** Gives each set its own numbers, all the same at first. Or goes back to the numbers of the first set for all of them. */
export function togglePerSet(movement: MovementDraft): MovementDraft {
  const { isPerSet, sets, targets } = movement;
  const [first = newTarget()] = targets;
  return isPerSet
    ? { ...movement, isPerSet: false, sets: text(countOwnSets(movement)), targets: [first] }
    : { ...movement, isPerSet: true, targets: Array.from({ length: parseCount(sets, mostSets) ?? 1 }, () => newRow(first)) };
}

/** Returns the numbers to save for each movement, or what is wrong with them. Everything can be left empty. */
export function checkNumbers(movements: MovementDraft[]): { content: Numbers[] } | { errors: Errors } {
  const errors: Errors = {};

  /** Null for an empty field. Adds what is wrong to the errors. */
  const read = (field: string, typed: string, parse: (typed: string) => number | null, problem: string) => {
    const value = typed.trim() === "" ? null : parse(typed);
    if (value === null && typed.trim() !== "") {
      errors[field] = problem;
    }

    return value;
  };

  /** Reads one number of reps, or a range. */
  const readReps = (set: string, from: string, to: string) => {
    const readCount = (field: string, typed: string) =>
      read(`${field}-${set}`, typed, (count) => parseCount(count, 1000), "Enter a whole number from 1 to 1000.");
    const reps = readCount("reps", from);
    const repsTo = readCount("repsTo", to);
    if (to.trim() !== "" && from.trim() === "") {
      errors[`reps-${set}`] = "Enter the lowest number of the range.";
    } else if (reps !== null && repsTo !== null && repsTo < reps) {
      errors[`repsTo-${set}`] = `Enter a number above ${String(reps)}, or leave this empty.`;
    }

    return { reps, repsTo: repsTo === reps ? null : repsTo };
  };

  const content = movements.map((movement): Numbers => {
    const { key, sets, isTimed, isPerSet, targets } = movement;
    const count = isPerSet ? countOwnSets(movement)
      : read(`sets-${key}`, sets, (typed) => parseCount(typed, mostSets), `Enter a whole number from 1 to ${String(mostSets)}.`);
    const checked = targets.map(({ key: set, reps, repsTo, time, weight, inKilograms }): Target => ({
      ...(isTimed ? { reps: null, repsTo: null } : readReps(set, reps, repsTo)),
      seconds: isTimed ? read(`time-${set}`, time, parseTime, "Enter seconds like 45, or minutes and seconds like 1:30.") : null,
      weight: read(`weight-${set}`, weight, parseWeight, "Enter a weight like 135 or 62.5."),
      inKilograms,
    }));
    const isEmpty = checked.every((target) => target.reps === null && target.seconds === null && target.weight === null);
    return { sets: count, targets: isEmpty ? [] : checked };
  });

  return Object.keys(errors).length > 0 ? { errors } : { content };
}

function describeTime(seconds: number) {
  const minutes = Math.floor(seconds / 60);
  return [minutes > 0 && `${String(minutes)} min`, seconds % 60 > 0 && `${String(seconds % 60)} s`].filter(Boolean).join(" ");
}

/** Such as "3 sets of 8-12 at 135 lb", or "8 reps at 135 lb, 6 reps at 145 lb". Empty when nothing was filled in. */
export function describeNumbers({ sets, targets }: Numbers, usesKilograms: boolean) {
  const describe = ({ reps, repsTo, seconds, weight, inKilograms }: Target, setCount: number | null) => {
    const range = [reps, repsTo].filter((number) => number !== null).join("-");
    const amount = seconds !== null ? describeTime(seconds) : reps === null || setCount !== null ? range : `${range} ${range === "1" ? "rep" : "reps"}`;
    const start = [setCount !== null && `${String(setCount)} ${setCount === 1 ? "set" : "sets"}`, amount].filter(Boolean).join(" of ");
    const load = weight === null ? "" : `${String(convertWeight(weight, inKilograms, usesKilograms))} ${unitOf(usesKilograms)}`;
    return [start, load].filter(Boolean).join(" at ");
  };

  if (targets.length > 1) {
    return targets.map((target) => describe(target, null) || "1 set").join(", ");
  }

  return describe(targets[0] ?? { reps: null, repsTo: null, seconds: null, weight: null, inKilograms: false }, sets);
}
