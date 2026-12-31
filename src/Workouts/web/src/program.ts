import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import { replace, useLocation, useParams, type LoaderFunctionArgs } from "react-router";
import { countDays, useToday, writeDate } from "./dates";
import { loadDays, type Day } from "./days";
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

/** What someone does on one date, whatever their program says. */
export interface ChangedDate {
  date: string;
  /** The ID of a day template. Empty for a rest day. */
  dayId: string;
}

interface Schedule {
  id: string;
  name: string;
  /** Whether it says what the person does now. The others wait until the person switches to them. */
  isCurrent: boolean;
  /** At least one for everyone who is signed in. After the last one, the first one starts again. */
  weeks: Week[];
  /** A Monday on which the first week started, when this is the current program. */
  start: string;
  /** The day the person switched to the current program. Null when they never switched. Unlike the start, it never moves. */
  since: string | null;
  /** The last day whose missed sessions the person skipped, together with those before it. Null when they never did. */
  skippedUntil: string | null;
  changedDates: ChangedDate[];
  usesKilograms: boolean;
}

export interface Program extends Schedule {
  /** Every day template the person has, also those that aren't in the program. */
  days: Day[];
}

/** What the server sends. It leaves out rest days. */
type SavedSchedule = Omit<Schedule, "weeks" | "changedDates"> & { changedDates: { date: string; dayId: string | null }[]; weeks: { id: string; days: (PlannedDay & { weekday: number })[] }[] };

/** The page of a week. It has the ID, because the week's number changes when an earlier week is deleted. */
export const weekAddress = (weekId: string) => `/program/${encodeURIComponent(weekId)}`;

/** The page with the numbers of a day of a week, such as monday. */
export const numbersAddress = (weekId: string, weekday: number) => `${weekAddress(weekId)}/${weekdays[weekday]?.toLowerCase() ?? ""}`;

let lastSave: Promise<unknown> = Promise.resolve();

/** Saves one thing at a time, so that the last choice made is also the last one saved. */
export function saveInTurn<T>(save: () => Promise<T>) {
  const result = lastSave.then(save);
  lastSave = result.catch(() => null); // The page that asked for it says what went wrong.
  return result;
}

/** Before loading a page, so that one that opens right after a choice shows it. */
export const waitForSaves = () => lastSave;

/** The program that has this week, or else the current one. Without any weeks when there is no such week. */
export async function loadSchedule(context: LoaderFunctionArgs["context"], weekId?: string): Promise<Schedule> {
  await waitForSaves();
  const saved = (await getOwnJson(context, weekId === undefined ? "/api/program" : savedWeekAddress(weekId))) as SavedSchedule | null;
  return {
    id: saved?.id ?? "",
    name: saved?.name ?? "",
    isCurrent: saved?.isCurrent ?? false,
    usesKilograms: saved?.usesKilograms ?? false,
    start: saved?.start ?? "",
    since: saved?.since ?? null,
    skippedUntil: saved?.skippedUntil ?? null,
    changedDates: (saved?.changedDates ?? []).map(({ date, dayId }) => ({ date, dayId: dayId ?? "" })),
    weeks: (saved?.weeks ?? []).map(({ id, days }) => ({
      id,
      days: weekdays.map((_, index) => days.find(({ weekday }) => weekday === index + 1) ?? { dayId: "", numbers: [] }),
    })),
  };
}

/** The program of the week in the address, or else the current one. Without any days or weeks when nobody is signed in. */
export async function loadProgram(args: LoaderFunctionArgs): Promise<Program> {
  const [days, schedule] = await Promise.all([loadDays(args), loadSchedule(args.context, args.params["week"])]);
  return { days: days ?? [], ...schedule };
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

/** The day template that the weeks of the program have for a date. Empty for a rest day. */
export const programDayId = (program: Schedule, date: string) => findDay(program, findPlace(program, date))?.dayId ?? "";

/** What to do on a date: the day template that it was changed to, or else the one in the program. Empty for a rest day. */
export const plannedDayId = (program: Schedule, date: string) =>
  program.changedDates.find((changed) => changed.date === date)?.dayId ?? programDayId(program, date);

/** The name of the program, and which of its weeks a date is in when it has more than one. */
export const describeWeek = (program: Schedule, date: string) =>
  `${program.name}${program.weeks.length > 1 ? `: week ${String(weekOf(findPlace(program, date)) + 1)} of ${String(program.weeks.length)}` : ""}`;

/**
 * Goes on to the page of the current week, which then stays open, also when the next week starts. It replaces the address,
 * or Back would only lead here again. So link to the week's own page instead, or that page replaces the one with the link.
 */
export async function openCurrentWeek({ context }: LoaderFunctionArgs) {
  const schedule = await loadSchedule(context);
  const week = schedule.weeks[weekOf(findPlace(schedule, writeDate(new Date())))];
  return week ? replace(weekAddress(week.id)) : null; // There are no weeks when nobody is signed in.
}

/** The week that the address is about. Null when there is no such week. */
export function useWeek(program: Program) {
  const { week: opened } = useParams();
  const place = findPlace(program, useToday());
  const current = program.isCurrent ? weekOf(place) : null;
  const index = program.weeks.findIndex(({ id }) => id === opened);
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

/** Adds a copy of the last week. When there is already one after it, that is the answer, so trying again doesn't add two. */
export const addWeek = (programId: string, lastWeekId: string | undefined) =>
  saveInTurn(() => sendJson("POST", "/api/program/weeks", { programId, lastWeekId, today: writeDate(new Date()) }));

/** Only for a week of the current program. */
export const setCurrentWeek = (weekId: string) =>
  saveInTurn(() => sendJson("PUT", "/api/program/current", { weekId, today: writeDate(new Date()) }));

export const deleteWeek = (weekId: string) => fetch(`${savedWeekAddress(weekId)}?today=${writeDate(new Date())}`, { method: "DELETE" });

/**
 * Chooses a day template for one date of the current program, or a rest day when the ID is empty. Choosing what the program
 * says undoes an earlier change.
 */
export const changeDate = (programId: string, date: string, dayId: string) =>
  saveInTurn(() => sendJson("PUT", `/api/program/dates/${encodeURIComponent(date)}`, { programId, dayId: dayId || null }));

/** Saves the numbers of a day, for the version of its day template that they were filled in for. */
export const saveNumbers = (weekId: string, weekday: number, day: Day, usesKilograms: boolean, movements: Numbers[]) =>
  sendJson("PUT", `${dayAddress(weekId, weekday)}/numbers`, { dayUpdatedAtUtc: day.updatedAtUtc, usesKilograms, movements });
