import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import type { Errors } from "@lifesync/shared/useForm";
import type { LoaderFunctionArgs } from "react-router";
import { agreement } from "./agreement";
import { addDays, mondayOf, writeDate } from "./dates";
import { convertExactly, convertWeight, parseWeight, roundToTenth, unitOf } from "./numbers";

/** What someone weighed on a day, in the unit that it was typed in. */
export interface Weight {
  /** Such as 2026-12-28. */
  date: string;
  weight: number;
  inKilograms: boolean;
}

export interface WeightState {
  /** Whether the person agreed to store their weight. */
  isTracked: boolean;
  /** The unit to ask for the weight in. */
  inKilograms: boolean;
  /** The newest day comes first. */
  weights: Weight[];
}

/** What is saved. Only the first weight needs an agreement. */
interface WeightEntry extends Weight {
  agreedTo: number | null;
}

const address = "/api/weights";

/** The first day that can have a weight. The same as in src/Workouts/WeightInput.cs. Change both together. */
export const firstDate = "2000-01-01";

/** Null when nobody is signed in. */
export const loadWeights = async ({ context }: LoaderFunctionArgs) => (await getOwnJson(context, address)) as WeightState | null;

/** Only this week and last week, for the start page. */
export const loadRecentWeights = async ({ context }: LoaderFunctionArgs) =>
  (await getOwnJson(context, `${address}?from=${addDays(mondayOf(writeDate(new Date())), -7)}`)) as WeightState | null;

export const saveWeight = (weight: WeightEntry) => sendJson("PUT", address, weight);

export const deleteWeight = (date: string) => fetch(`${address}/${encodeURIComponent(date)}`, { method: "DELETE" });

export const deleteWeights = () => fetch(address, { method: "DELETE" });

/** What is wrong with the weight of an adult, or null. The limits are the same as in src/Workouts/Weights.cs. Change both together. */
export function checkWeight(weight: number | null, inKilograms: boolean) {
  const kilograms = convertExactly(weight ?? 0, inKilograms, true);
  return kilograms >= 25 && kilograms <= 400 ? null : inKilograms ? "Enter a weight from 25 to 400 kg, with up to 2 decimals." : "Enter a weight from 56 to 881 lb, with up to 2 decimals.";
}

/** Returns what to save, or what is wrong with it. The weight is as it was typed. */
export function checkEntry(
  { date, weight: typed, inKilograms }: Omit<Weight, "weight"> & { weight: string }, today: string, agrees = true, isFirst = false,
): { content: WeightEntry } | { errors: Errors } {
  const weight = parseWeight(typed);
  const problem = checkWeight(weight, inKilograms);
  const errors: Errors = {
    ...(date === "" ? { date: "Enter the date." }
      : date > today ? { date: "Choose today or an earlier date." }
      : date < firstDate && { date: "Choose a date from January 1, 2000 on." }),
    ...(problem !== null && { weight: problem }),
    ...(!agrees && { agrees: "You need to agree before anything can be stored." }),
  };
  return weight === null || Object.keys(errors).length > 0 ? { errors } : { content: { date, weight, inKilograms, agreedTo: isFirst ? agreement : null } };
}

const write = (weight: number, inKilograms: boolean) => `${String(weight)} ${unitOf(inKilograms)}`;

/** Such as "176.4 lb". */
export const describeWeight = ({ weight, inKilograms }: Weight, toKilograms: boolean) => write(convertWeight(weight, inKilograms, toKilograms), toKilograms);

/** The average of the seven days from a Monday, rounded only at the end. Null without any weights. */
function averageWeek(weights: Weight[], monday: string, toKilograms: boolean) {
  const end = addDays(monday, 7);
  const week = weights.filter(({ date }) => date >= monday && date < end).map(({ weight, inKilograms }) => convertExactly(weight, inKilograms, toKilograms));
  return week.length === 0 ? null : roundToTenth(week.reduce((sum, weight) => sum + weight, 0) / week.length);
}

/**
 * This week's average against last week's, because single days differ. It only says what changed, and never whether that
 * is good or bad. Null when both weeks are empty.
 */
export function compareWeeks(weights: Weight[], today: string, inKilograms: boolean) {
  const monday = mondayOf(today);
  const current = averageWeek(weights, monday, inKilograms);
  const last = averageWeek(weights, addDays(monday, -7), inKilograms);
  if (current === null) {
    return last === null ? null : `Last week's average was ${write(last, inKilograms)}.`;
  }

  const start = `This week's average so far is ${write(current, inKilograms)}`;
  if (last === null) {
    return `${start}.`;
  }

  const change = roundToTenth(current - last);
  return change === 0 ? `${start}, the same as last week's.`
    : `${start}, ${write(Math.abs(change), inKilograms)} ${change < 0 ? "less" : "more"} than last week's ${write(last, inKilograms)}.`;
}
