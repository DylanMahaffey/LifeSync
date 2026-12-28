import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import { useSyncExternalStore } from "react";
import type { LoaderFunctionArgs } from "react-router";
import { loadDay, loadDays, type Day } from "./days";
import type { Numbers } from "./numbers";

export const weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

export interface Program {
  /** Every day template the person has, also those that aren't in the week. */
  days: Day[];
  /** The ID of the day template for each day, from Monday to Sunday. Empty for a rest day. */
  week: string[];
  /** For each day, what to do for the movements of its day template, in the same order. Empty for a rest day. */
  numbers: Numbers[][];
  usesKilograms: boolean;
}

/** What the server sends. It leaves out rest days. */
interface SavedProgram {
  usesKilograms: boolean;
  days: { weekday: number; dayId: string; numbers: Numbers[] }[];
}

/** The page with the numbers of a day, such as /program/monday. */
export const numbersAddress = (index: number) => `/program/${weekdays[index]?.toLowerCase() ?? ""}`;

let lastSave: Promise<unknown> = Promise.resolve();

export async function loadWeek(context: LoaderFunctionArgs["context"]) {
  await lastSave; // So that a page that opens right after a choice shows it.
  const saved = (await getOwnJson(context, "/api/program")) as SavedProgram | null;
  const chosen = weekdays.map((_, index) => saved?.days.find(({ weekday }) => weekday === index + 1));
  return {
    week: chosen.map((day) => day?.dayId ?? ""),
    numbers: chosen.map((day) => day?.numbers ?? []),
    usesKilograms: saved?.usesKilograms ?? false,
  };
}

/** Without any days when nobody is signed in. */
export async function loadProgram(args: LoaderFunctionArgs): Promise<Program> {
  const [days, week] = await Promise.all([loadDays(args), loadWeek(args.context)]);
  return { days: days ?? [], ...week };
}

/** A day template, and the names of the days of the week that it is used on. */
export async function loadDayInWeek(args: LoaderFunctionArgs) {
  const [day, { week }] = await Promise.all([loadDay(args), loadWeek(args.context)]);
  return { day, usedOn: weekdays.filter((_, index) => day !== null && week[index] === day.id) };
}

/** Saves the day template for one day, or a rest day when the ID is empty. Returns what went wrong, or null. */
async function send(index: number, dayId: string) {
  const address = `/api/program/${String(index + 1)}`;
  const name = weekdays[index] ?? "";
  try {
    const response = await (dayId === "" ? fetch(address, { method: "DELETE" }) : sendJson("PUT", address, { dayId }));
    if (response.ok) {
      return null;
    }

    if (response.status === 404) {
      return `${name} wasn't changed, because that day template has been deleted.`;
    }

    return response.status === 401
      ? `${name} wasn't changed, because you've been signed out. Sign in again in another tab, then choose again here.`
      : `${name} wasn't changed. Try again in a moment.`;
  } catch {
    return `${name} wasn't changed, because the server can't be reached. Check your connection and try again.`;
  }
}

/** Saves one choice at a time, so that the last one made is also the last one saved. */
export function saveChoice(index: number, dayId: string) {
  const save = lastSave.then(() => send(index, dayId));
  lastSave = save;
  return save;
}

/** Saves the numbers of a day, for the version of its day template that they were filled in for. */
export const saveNumbers = (index: number, day: Day, usesKilograms: boolean, movements: Numbers[]) =>
  sendJson("PUT", `/api/program/${String(index + 1)}/numbers`, { dayUpdatedAtUtc: day.updatedAtUtc, usesKilograms, movements });

const readToday = () => (new Date().getDay() + 6) % 7;

function onReturn(update: () => void) {
  document.addEventListener("visibilitychange", update);
  return () => { document.removeEventListener("visibilitychange", update); };
}

/** The place of today in the week, from 0 for Monday. Also right when a page that was left open is looked at again. */
export const useToday = () => useSyncExternalStore(onReturn, readToday);
