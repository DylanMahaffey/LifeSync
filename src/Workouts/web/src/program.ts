import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import { useLocation, useParams, type LoaderFunctionArgs } from "react-router";
import { countDays, writeDate } from "./dates";
import { loadDay, loadDays, type Day } from "./days";
import type { Numbers } from "./numbers";

export const weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

/** The limit is the same as in src/Workouts/ProgramEndpoints.cs. Change both together. */
export const mostWeeks = 52;

export interface PlannedDay {
  /** The ID of a day template. Empty for a rest day. */
  dayId: string;
  /** What to do for the movements of the day template, in the same order. */
  numbers: Numbers[];
}

export interface Week {
  id: string;
  /** From Monday to Sunday. */
  days: PlannedDay[];
}

interface Schedule {
  /** At least one for everyone who is signed in. After the last one, the first one starts again. */
  weeks: Week[];
  /** A Monday on which the first week started. */
  start: string;
  usesKilograms: boolean;
}

export interface Program extends Schedule {
  /** Every day template the person has, also those that aren't in the program. */
  days: Day[];
}

/** What the server sends. It leaves out rest days. */
type SavedSchedule = Omit<Schedule, "weeks"> & { weeks: { id: string; days: (PlannedDay & { weekday: number })[] }[] };

/** The page of a week, such as /program/2. */
export const weekAddress = (index: number) => `/program/${String(index + 1)}`;

/** The page with the numbers of a day, such as /program/2/monday. */
export const numbersAddress = (week: number, weekday: number) => `${weekAddress(week)}/${weekdays[weekday]?.toLowerCase() ?? ""}`;

let lastSave: Promise<unknown> = Promise.resolve();

/** Saves one thing at a time, so that the last choice made is also the last one saved. */
function saveInTurn<T>(save: () => Promise<T>) {
  const result = lastSave.then(save);
  lastSave = result.catch(() => null); // The page that asked for it says what went wrong.
  return result;
}

export async function loadSchedule(context: LoaderFunctionArgs["context"]): Promise<Schedule> {
  await lastSave; // So that a page that opens right after a choice shows it.
  const saved = (await getOwnJson(context, "/api/program")) as SavedSchedule | null;
  return {
    usesKilograms: saved?.usesKilograms ?? false,
    start: saved?.start ?? "",
    weeks: (saved?.weeks ?? []).map(({ id, days }) => ({
      id,
      days: weekdays.map((_, index) => days.find(({ weekday }) => weekday === index + 1) ?? { dayId: "", numbers: [] }),
    })),
  };
}

/** Without any days or weeks when nobody is signed in. */
export async function loadProgram(args: LoaderFunctionArgs): Promise<Program> {
  const [days, schedule] = await Promise.all([loadDays(args), loadSchedule(args.context)]);
  return { days: days ?? [], ...schedule };
}

/** A day template, and the names of the days in the program that it is used on. */
export async function loadDayInProgram(args: LoaderFunctionArgs) {
  const [day, { weeks }] = await Promise.all([loadDay(args), loadSchedule(args.context)]);
  const usedOn = weeks.flatMap((week, index) => weekdays
    .filter((_, weekday) => day !== null && week.days[weekday]?.dayId === day.id)
    .map((name) => weeks.length > 1 ? `${name} of week ${String(index + 1)}` : name));
  return { day, usedOn };
}

/**
 * The place of a date in the program: from 0 for the Monday of the first week, to the Sunday of the last one. FindCurrent
 * in src/Workouts/ProgramEndpoints.cs counts the same way.
 */
export function findPlace({ weeks, start }: Schedule, date: string) {
  const length = weeks.length * 7;
  return ((countDays(start, date) % length) + length) % length; // Also right for a date before the start.
}

export const weekOf = (place: number) => Math.floor(place / 7);

export const findDay = ({ weeks }: Schedule, place: number) => weeks[weekOf(place)]?.days[place % 7];

/** The week that the address is about, or else the current one. Null when there is no such week. */
export function useWeek(program: Program) {
  const { week: number } = useParams();
  const current = weekOf(findPlace(program, writeDate(new Date())));
  const index = number === undefined ? current : program.weeks.findIndex((_, place) => String(place + 1) === number);
  const week = program.weeks[index];
  return week ? { week, index, current } : null;
}

/** Where someone came from to change a day template: the week they were working on. */
export function useProgramAddress() {
  const state: unknown = useLocation().state;
  return typeof state === "string" ? state : "/program";
}

const savedWeekAddress = (weekId: string) => `/api/program/weeks/${encodeURIComponent(weekId)}`;
const dayAddress = (weekId: string, weekday: number) => `${savedWeekAddress(weekId)}/${String(weekday + 1)}`;

/** Saves the day template for one day, or a rest day when the ID is empty. Returns what went wrong, or null. */
async function send(weekId: string, weekday: number, dayId: string) {
  const address = dayAddress(weekId, weekday);
  const name = weekdays[weekday] ?? "";
  try {
    const response = await (dayId === "" ? fetch(address, { method: "DELETE" }) : sendJson("PUT", address, { dayId }));
    if (response.ok) {
      return null;
    }

    if (response.status === 404) {
      return `${name} wasn't changed, because that day template or this week has been deleted.`;
    }

    return response.status === 401
      ? `${name} wasn't changed, because you've been signed out. Sign in again in another tab, then choose again here.`
      : `${name} wasn't changed. Try again in a moment.`;
  } catch {
    return `${name} wasn't changed, because the server can't be reached. Check your connection and try again.`;
  }
}

export const saveChoice = (weekId: string, weekday: number, dayId: string) => saveInTurn(() => send(weekId, weekday, dayId));

/** Adds a copy of the last week. */
export const addWeek = () => saveInTurn(() => sendJson("POST", "/api/program/weeks", { today: writeDate(new Date()) }));

export const setCurrentWeek = (weekId: string) =>
  saveInTurn(() => sendJson("PUT", "/api/program/current", { weekId, today: writeDate(new Date()) }));

export const deleteWeek = (weekId: string) => fetch(`${savedWeekAddress(weekId)}?today=${writeDate(new Date())}`, { method: "DELETE" });

/** Saves the numbers of a day, for the version of its day template that they were filled in for. */
export const saveNumbers = (weekId: string, weekday: number, day: Day, usesKilograms: boolean, movements: Numbers[]) =>
  sendJson("PUT", `${dayAddress(weekId, weekday)}/numbers`, { dayUpdatedAtUtc: day.updatedAtUtc, usesKilograms, movements });
