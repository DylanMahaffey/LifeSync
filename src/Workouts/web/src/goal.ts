import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import type { Errors } from "@lifesync/shared/useForm";
import { redirect, type LoaderFunctionArgs } from "react-router";
import { convertWeight, parseWeight, showWeight } from "./numbers";

export const goals = {
  LoseWeight: "Lose weight",
  LoseFatBuildMuscle: "Lose fat and build muscle",
  Maintain: "Maintain my physique",
  BuildMuscle: "Build muscle",
};

export const paces = {
  Gentle: "Gentle: 250 calories a day less than you burn",
  Standard: "Standard: 500 calories a day less than you burn",
};

export const activities = {
  Low: "Mostly sitting, with little exercise",
  Moderate: "Mostly sitting, with exercise on most days",
  High: "On my feet for much of the day, with exercise on most days",
  VeryHigh: "Heavy physical work, or hard exercise every day",
};

export const formulas = {
  ForWomen: "The one for women",
  ForMen: "The one for men",
  Average: "The average of both",
};

export type GoalKind = keyof typeof goals;
type Pace = keyof typeof paces;
type Activity = keyof typeof activities;
type Formula = keyof typeof formulas;

/** What someone chose instead of the calculated numbers. Null for what is calculated. */
export interface OwnNumbers {
  calories: number | null;
  proteinFrom: number | null;
  proteinTo: number | null;
}

interface Answers {
  kind: GoalKind;
  /** Only for losing weight. */
  pace: Pace | null;
  birthYear: number;
  /** In centimeters. */
  height: number;
  weight: number;
  inKilograms: boolean;
  activity: Activity;
  formula: Formula;
}

export interface Goal extends Answers {
  updatedAtUtc: string;
  /** The server has the formulas, in Nutrition.cs. */
  calculated: {
    resting: number;
    burned: number;
    calories: number;
    /** Whether the calories would be lower, if there wasn't a limit. */
    isLowest: boolean;
    proteinFrom: number;
    proteinTo: number;
    proteinPerKilogramFrom: number;
    proteinPerKilogramTo: number;
    /** The kilograms that the protein is for. */
    proteinWeight: number;
    isProteinWeightLower: boolean;
  };
  lowestCalories: number;
  own: OwnNumbers;
}

export interface GoalState {
  /** Whether the start page no longer asks for a goal. */
  isHidden: boolean;
  usesKilograms: boolean;
  goal: Goal | null;
}

const address = "/api/goal";

/** Null when nobody is signed in. */
export const loadGoal = async ({ context }: LoaderFunctionArgs) => (await getOwnJson(context, address)) as GoalState | null;

/** Someone without a goal gets the page to set one. */
export async function loadSavedGoal(args: LoaderFunctionArgs) {
  const state = await loadGoal(args);
  return state && !state.goal ? redirect("/goal/edit") : state?.goal ?? null;
}

/** What to eat in a day: what the person chose, or else what was calculated. */
export const numbersOf = ({ calculated, own }: Goal) => ({
  calories: own.calories ?? calculated.calories,
  proteinFrom: own.proteinFrom ?? calculated.proteinFrom,
  proteinTo: own.proteinTo ?? calculated.proteinTo,
});

export const writeCount = (count: number) => count.toLocaleString("en");

/** The version of the text in GoalForm.tsx that people agree to. Raise it in src/Workouts/GoalInput.cs too. */
const agreement = 1;

const centimetersPerInch = 2.54;

/** The height as it is being typed, in centimeters or in feet and inches. */
interface HeightDraft {
  centimeters: string;
  feet: string;
  inches: string;
  isMetric: boolean;
}

/** The answers as they are being typed. */
export interface GoalDraft {
  kind: GoalKind | "";
  pace: Pace;
  birthYear: string;
  height: HeightDraft;
  weight: string;
  inKilograms: boolean;
  activity: Activity | "";
  formula: Formula | "";
  canUseNumbers: boolean;
  agrees: boolean;
}

/** Reads a whole number, or null if it isn't one in this range. */
function parseWhole(typed: string, least: number, most: number) {
  const number = /^\d+$/.test(typed.trim()) ? Number(typed) : -1;
  return number >= least && number <= most ? number : null;
}

/** Nothing typed means no inches. */
const parseInches = (typed: string) => typed.trim() === "" ? 0 : parseWhole(typed, 0, 11);

function parseCentimeters({ centimeters, feet, inches, isMetric }: HeightDraft) {
  if (isMetric) {
    return parseWhole(centimeters, 100, 250);
  }

  const wholeFeet = parseWhole(feet, 3, 8);
  const wholeInches = parseInches(inches);
  const height = wholeFeet === null || wholeInches === null ? 0 : (wholeFeet * 12 + wholeInches) * centimetersPerInch;
  return height >= 100 && height <= 250 ? Math.round(height * 10) / 10 : null;
}

function writeHeight(centimeters: number, isMetric: boolean): HeightDraft {
  const inches = Math.round(centimeters / centimetersPerInch);
  return {
    centimeters: String(Math.round(centimeters)),
    feet: String(Math.floor(inches / 12)),
    inches: String(inches % 12),
    isMetric,
  };
}

/** The height with something else typed into one field. The other unit is emptied, so that its old height can't come back. */
export const typeHeight = (height: HeightDraft, name: "centimeters" | "feet" | "inches", typed: string): HeightDraft =>
  ({ ...height, ...(height.isMetric ? { feet: "", inches: "" } : { centimeters: "" }), [name]: typed });

/** What the height fields show. What can't be read isn't changed to the other unit. */
export function showHeight(height: HeightDraft, isMetric: boolean): HeightDraft {
  const parsed = height.isMetric === isMetric ? null : parseCentimeters(height);
  return parsed === null ? { ...height, isMetric } : writeHeight(parsed, isMetric);
}

/** Starts empty for a new goal, apart from the one that was chosen on the start page. */
export const draftGoal = (goal: Goal | null, chosen: string | null, usesKilograms: boolean): GoalDraft => goal ? {
  ...goal,
  pace: goal.pace ?? "Gentle",
  birthYear: String(goal.birthYear),
  height: writeHeight(goal.height, goal.inKilograms),
  weight: String(goal.weight),
  canUseNumbers: false,
  agrees: true,
} : {
  kind: chosen !== null && Object.hasOwn(goals, chosen) ? chosen as GoalKind : "",
  pace: "Gentle",
  birthYear: "",
  height: { centimeters: "", feet: "", inches: "", isMetric: usesKilograms },
  weight: "",
  inKilograms: usesKilograms,
  activity: "",
  formula: "",
  canUseNumbers: false,
  agrees: false,
};

/** Says what is wrong with a height that can't be read, at the field where it is. */
function checkHeight(height: HeightDraft, isMetric: boolean): Errors {
  if (isMetric) {
    return { centimeters: "Enter a height from 100 to 250 cm." };
  }

  const feet = "Enter a height from 3 feet 4 inches to 8 feet 2 inches.";
  return parseInches(height.inches) === null && height.feet.trim() !== "" ? { inches: "Enter a whole number from 0 to 11." } : { feet };
}

/** Returns what to save, in the units that the form shows, or what is wrong with it. */
export function checkGoal(draft: GoalDraft, isMetric: boolean, opened: Goal | null) {
  const { kind, activity, formula, canUseNumbers, agrees } = draft;
  const year = new Date().getFullYear();
  const birthYear = parseWhole(draft.birthYear, 1900, year);
  const height = parseCentimeters(showHeight(draft.height, isMetric));
  const weight = parseWeight(showWeight(draft, isMetric));
  const kilograms = convertWeight(weight ?? 0, isMetric, true);
  const errors: Errors = {
    ...(kind === "" && { kind: "Choose a goal." }),
    ...(birthYear === null && { birthYear: "Enter a year like 1990." }),
    ...(birthYear !== null && year - birthYear < 18 && { birthYear: "These numbers are only for adults." }),
    ...(height === null && checkHeight(draft.height, isMetric)),
    ...((kilograms < 25 || kilograms > 400) && { weight: isMetric ? "Enter a weight from 25 to 400 kg." : "Enter a weight from 56 to 881 lb." }),
    ...(activity === "" && { activity: "Choose what fits you best." }),
    ...(formula === "" && { formula: "Choose a formula." }),
    ...(!canUseNumbers && { canUseNumbers: "These numbers aren't made for people under 18, or who are pregnant or breastfeeding. A doctor or dietitian can help you with yours." }),
    ...(!opened && !agrees && { agrees: "You need to agree before anything can be stored." }),
  };
  return Object.keys(errors).length > 0 ? { errors } : {
    content: {
      kind, pace: kind === "LoseWeight" ? draft.pace : null, birthYear, height, weight, inKilograms: isMetric, activity, formula, canUseNumbers,
      agreedTo: opened ? null : agreement, updatedAtUtc: opened?.updatedAtUtc ?? null,
    },
  };
}

/** The numbers of someone's own as they are being typed. */
export type OwnDraft = Record<keyof OwnNumbers, string>;

/** Returns the numbers to save, or what is wrong with them. An empty one is calculated. */
export function checkOwnNumbers({ calories, proteinFrom, proteinTo }: OwnDraft, lowestCalories: number): { content: OwnNumbers } | { errors: Errors } {
  const read = (typed: string, least: number, most: number) => typed.trim() === "" ? null : parseWhole(typed, least, most) ?? undefined;
  const content = { calories: read(calories, lowestCalories, 10_000), proteinFrom: read(proteinFrom, 1, 500), proteinTo: read(proteinTo, 1, 500) };
  const isHalf = (content.proteinFrom === null) !== (content.proteinTo === null);
  const errors: Errors = {
    ...(content.calories === undefined && { calories: `Enter a whole number from ${writeCount(lowestCalories)} to 10,000. Fewer calories need a doctor's advice.` }),
    ...(content.proteinFrom === undefined && { proteinFrom: "Enter a whole number from 1 to 500." }),
    ...(content.proteinTo === undefined && { proteinTo: "Enter a whole number from 1 to 500." }),
    ...(isHalf && { [content.proteinFrom === null ? "proteinFrom" : "proteinTo"]: "Fill in both numbers, or leave both empty." }),
    ...(content.proteinFrom && content.proteinTo && content.proteinTo < content.proteinFrom && { proteinTo: `Enter ${String(content.proteinFrom)} or more.` }),
  };
  return Object.keys(errors).length > 0 ? { errors } : { content: content as OwnNumbers };
}

export const saveGoal = (content: unknown) => sendJson("PUT", address, content);

export const saveOwnNumbers = ({ updatedAtUtc }: Goal, numbers: OwnNumbers) => sendJson("PUT", `${address}/numbers`, { updatedAtUtc, numbers });

export const hideGoal = () => sendJson("PUT", `${address}/hidden`, { isHidden: true });

export const deleteGoal = () => fetch(address, { method: "DELETE" });
