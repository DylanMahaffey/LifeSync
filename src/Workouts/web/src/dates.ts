import { useSyncExternalStore } from "react";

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

/** The first day that something can be logged for. The same as in src/Workouts/WeekInput.cs. Change both together. */
export const firstDate = "2000-01-01";

/** What is wrong with the date of something that was logged, or null. */
export const checkDate = (date: string, today: string) =>
  (date === "" ? "Enter the date."
    : date > today ? "Choose today or an earlier date."
    : date < firstDate ? "Choose a date from January 1, 2000 on."
    : null);

/** Whether something could be logged for what an address says is a date. False for a day that doesn't exist. */
export const isPastDate = (date: string, today: string) => addDays(date, 0) === date && checkDate(date, today) === null;

/** The Monday of the week that a date is in. */
export const mondayOf = (date: string) => addDays(date, -((readDate(date).getDay() + 6) % 7));

/** Such as "Monday, December 28, 2026", or "Dec 28, 2026" when it has to be short. */
export const describeDate = (date: string, style: "full" | "medium" = "full") => new Intl.DateTimeFormat("en", { dateStyle: style }).format(readDate(date));

/** How many days the last date is after the first. Rounded, because a day has 23 or 25 hours when the clocks change. */
export const countDays = (from: string, to: string) => Math.round((readDate(to).getTime() - readDate(from).getTime()) / 86_400_000);

const readToday = () => writeDate(new Date());

function onReturn(update: () => void) {
  document.addEventListener("visibilitychange", update);
  return () => { document.removeEventListener("visibilitychange", update); };
}

/** The date of today. Also right when a page that was left open is looked at again. */
export const useToday = () => useSyncExternalStore(onReturn, readToday);
