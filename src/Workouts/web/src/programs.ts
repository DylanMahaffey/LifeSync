import { describeDate, weekdays, writeDate } from "@lifesync/shared/dates";
import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import type { LoaderFunctionArgs } from "react-router";
import { loadDay } from "./days";
import { loadSchedule, saveInTurn, waitForSaves } from "./program";

/** What the list shows of a program. */
export interface ProgramSummary {
  id: string;
  name: string;
  isCurrent: boolean;
  /** How many weeks it has. */
  weeks: number;
  firstWeekId: string;
  /** The day templates that are in any of its weeks. */
  dayIds: string[];
}

/** The limit is the same as in src/Workouts/ProgramInput.cs. Change both together. */
export const longestName = 100;

export const countWeeks = (weeks: number) => weeks === 1 ? "1 week" : `${String(weeks)} weeks`;

async function loadAll(context: LoaderFunctionArgs["context"]) {
  await waitForSaves();
  return ((await getOwnJson(context, "/api/programs")) ?? []) as ProgramSummary[];
}

/** In the order in which they were added. Without any when nobody is signed in. */
export const loadPrograms = ({ context }: LoaderFunctionArgs) => loadAll(context);

/** Null when there is no such program, or when it is someone else's. */
export const loadSavedProgram = async ({ context, params }: LoaderFunctionArgs) =>
  (await loadAll(context)).find(({ id }) => id === params["id"]) ?? null;

/**
 * A day template, the names of the days in the current program that it is used on, the other programs that have it, and
 * the dates from today on that were changed to it.
 */
export async function loadDayInPrograms(args: LoaderFunctionArgs) {
  const [day, { weeks, changedDates }, programs] = await Promise.all([loadDay(args), loadSchedule(args.context), loadAll(args.context)]);
  const usedOn = weeks.flatMap((week, index) => weekdays
    .filter((_, weekday) => day !== null && week.days[weekday]?.dayId === day.id)
    .map((name) => weeks.length > 1 ? `${name} of week ${String(index + 1)}` : name));
  const usedIn = programs.filter(({ isCurrent, dayIds }) => !isCurrent && day !== null && dayIds.includes(day.id)).map(({ name }) => name);
  const today = writeDate(new Date());
  const changedOn = changedDates.filter(({ date, dayId }) => day !== null && dayId === day.id && date >= today).map(({ date }) => describeDate(date));
  return { day, usedOn, usedIn, changedOn };
}

const address = (id: string) => `/api/programs/${encodeURIComponent(id)}`;

/**
 * Adds a program with one week of rest days, or with the weeks of the one to copy. The answer is its first week. Sending it
 * again with the same ID only changes its name, instead of adding it twice.
 */
export const addProgram = (id: string, name: string, copyOf: string) =>
  saveInTurn(() => sendJson("POST", "/api/programs", { id, name, copyOf: copyOf || null }));

/** Makes this the current program, from its first week. */
export const switchProgram = (id: string) =>
  saveInTurn(() => sendJson("PUT", `${address(id)}/current`, { today: writeDate(new Date()) }));

export const renameProgram = (id: string, name: string) => sendJson("PUT", address(id), { name });

export const deleteProgram = (id: string) => fetch(address(id), { method: "DELETE" });
