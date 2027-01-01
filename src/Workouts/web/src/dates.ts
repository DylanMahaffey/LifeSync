import { addDays } from "@lifesync/shared/dates";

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
