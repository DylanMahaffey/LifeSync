import { newRow, type Row } from "@lifesync/shared/rows";
import type { Errors } from "@lifesync/shared/useForm";
import { longestTitle, type Day, type DayContent } from "./days";

/** A day as it is being typed, before it is checked. */
export interface Draft {
  title: string;
  movements: Row<{ name: string }>[];
}

export const newMovement = (name = "") => newRow({ name });

export const newDraft = (): Draft => ({ title: "", movements: [newMovement()] });

export const draftOf = ({ title, movements }: Day): Draft => ({ title, movements: movements.map(newMovement) });

/** A copy with a title of its own, so that people can tell the two apart. */
export function draftVariant(original: Day): Draft {
  const ending = " (variant)";
  return { ...draftOf(original), title: original.title.slice(0, longestTitle - ending.length) + ending };
}

/** Moves a row up or down by one place. */
export function moveRow<T extends { key: string }>(rows: T[], key: string, step: 1 | -1) {
  const from = rows.findIndex((row) => row.key === key);
  return rows.toSpliced(from, 1).toSpliced(from + step, 0, ...rows.slice(from, from + 1));
}

/** Returns the day to save, or what is wrong with it. Empty rows are left out. */
export function checkDraft({ title, movements }: Draft): { content: DayContent } | { errors: Errors } {
  const errors: Errors = {};
  if (!title.trim()) {
    errors["title"] = "Enter a title.";
  }

  const names = movements.map(({ name }) => name.trim()).filter((name) => name !== "");
  const [first] = movements;
  if (names.length === 0 && first) {
    errors[`movement-${first.key}`] = "Enter at least one movement.";
  }

  return Object.keys(errors).length > 0 ? { errors } : { content: { title, movements: names } };
}
