import { useSyncExternalStore } from "react";

export const weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

/** The date where the person is, such as 2026-12-28. */
export const writeDate = (date: Date) =>
  [String(date.getFullYear()).padStart(4, "0"), ...[date.getMonth() + 1, date.getDate()].map((part) => String(part).padStart(2, "0"))].join("-");

/** Noon, so that it stays the same day when the clocks change. */
const readDate = (date: string) => new Date(`${date}T12:00:00`);

export function addDays(date: string, days: number) {
  const moved = readDate(date);
  moved.setDate(moved.getDate() + days);
  return writeDate(moved);
}

/** Whether what an address says is a date. False for a day that doesn't exist. */
export const isDate = (text: string) => addDays(text, 0) === text;

/** The Monday of the week that a date is in. */
export const mondayOf = (date: string) => addDays(date, -((readDate(date).getDay() + 6) % 7));

/** Such as "Monday, December 28, 2026", or "Dec 28, 2026" when it has to be short. */
export const describeDate = (date: string, style: "full" | "medium" = "full") => new Intl.DateTimeFormat("en", { dateStyle: style }).format(readDate(date));

/** A time of day such as "18:30", or "18:30:00", as "6:30 PM". */
export const describeTime = (time: string) => new Intl.DateTimeFormat("en", { timeStyle: "short" }).format(new Date(`2000-01-01T${time}`));

/** How many days the last date is after the first. Rounded, because a day has 23 or 25 hours when the clocks change. */
export const countDays = (from: string, to: string) => Math.round((readDate(to).getTime() - readDate(from).getTime()) / 86_400_000);

export const readToday = () => writeDate(new Date());

function onReturn(update: () => void) {
  document.addEventListener("visibilitychange", update);
  return () => { document.removeEventListener("visibilitychange", update); };
}

/** The date of today. Also right when a page that was left open is looked at again. */
export const useToday = () => useSyncExternalStore(onReturn, readToday);
