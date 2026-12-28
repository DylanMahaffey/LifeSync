import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import { useSyncExternalStore } from "react";
import type { LoaderFunctionArgs } from "react-router";
import { loadDay, loadDays, type Day } from "./days";

export const weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

export interface Program {
  /** Every day template the person has, also those that aren't in the week. */
  days: Day[];
  /** The ID of the day template for each day, from Monday to Sunday. Empty for a rest day. */
  week: string[];
}

let lastSave: Promise<unknown> = Promise.resolve();

async function loadWeek(context: LoaderFunctionArgs["context"]) {
  await lastSave; // So that a page that opens right after a choice shows it.
  const chosen = (await getOwnJson(context, "/api/program")) as { weekday: number; dayId: string }[] | null;
  return weekdays.map((_, index) => chosen?.find(({ weekday }) => weekday === index + 1)?.dayId ?? "");
}

/** Without any days when nobody is signed in. */
export async function loadProgram(args: LoaderFunctionArgs): Promise<Program> {
  const [days, week] = await Promise.all([loadDays(args), loadWeek(args.context)]);
  return { days: days ?? [], week };
}

/** A day template, and the names of the days of the week that it is used on. */
export async function loadDayInWeek(args: LoaderFunctionArgs) {
  const [day, week] = await Promise.all([loadDay(args), loadWeek(args.context)]);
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

const readToday = () => (new Date().getDay() + 6) % 7;

function onReturn(update: () => void) {
  document.addEventListener("visibilitychange", update);
  return () => { document.removeEventListener("visibilitychange", update); };
}

/** The place of today in the week, from 0 for Monday. Also right when a page that was left open is looked at again. */
export const useToday = () => useSyncExternalStore(onReturn, readToday);
