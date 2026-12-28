import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import { redirect, type LoaderFunctionArgs } from "react-router";
import type { Numbers, Target } from "./numbers";
import { loadProgram, loadWeek, type Program } from "./program";

/** A movement of a workout: what was planned, and the sets that were done. None when it was skipped. */
export interface LoggedMovement {
  name: string;
  plan: Numbers;
  sets: Target[];
}

/** The limits are the same as in src/Workouts/WorkoutInput.cs. Change both together. */
export interface WorkoutContent {
  /** The day it was done, such as 2026-12-28. */
  date: string;
  title: string;
  /** False while the person is still logging sets. */
  isFinished: boolean;
  movements: LoggedMovement[];
}

/** What the server answers after a save. */
export interface SavedWorkout {
  id: string;
  /** Says which version this is, so that a change can't replace a newer one. */
  updatedAtUtc: string;
}

export interface Workout extends SavedWorkout {
  workout: WorkoutContent;
}

/** What the lists show of a workout. */
export type WorkoutSummary = { id: string } & Omit<WorkoutContent, "movements">;

const address = (id: string) => `/api/workouts/${encodeURIComponent(id)}`;

/** Without any when nobody is signed in. */
export const loadWorkouts = async ({ context }: LoaderFunctionArgs) =>
  ((await getOwnJson(context, "/api/workouts")) ?? []) as WorkoutSummary[];

export async function loadStart(args: LoaderFunctionArgs) {
  const [program, workouts] = await Promise.all([loadProgram(args), loadWorkouts(args)]);
  return { program, workouts };
}

/** A workout, or null when there is no such one, and the unit to show its weights in. */
export async function loadWorkout({ context, params }: LoaderFunctionArgs) {
  const [saved, { usesKilograms }] = await Promise.all([getOwnJson(context, address(params["id"] ?? "")), loadWeek(context)]);
  return { saved: saved as Workout | null, usesKilograms };
}

/** Only an open workout can be logged set by set. */
export async function loadOpenWorkout(args: LoaderFunctionArgs) {
  const loaded = await loadWorkout(args);
  return loaded.saved?.workout.isFinished ? redirect(`/workouts/${loaded.saved.id}`) : loaded;
}

/** Someone who begins a workout while another is still open gets that one back. */
export const addWorkout = (workout: WorkoutContent) => sendJson("POST", "/api/workouts", workout);

export const saveWorkout = ({ id, updatedAtUtc }: SavedWorkout, workout: WorkoutContent) =>
  sendJson("PUT", address(id), { updatedAtUtc, workout });

export const deleteWorkout = (id: string) => fetch(address(id), { method: "DELETE" });

/** The date where the person is, such as 2026-12-28. */
export const writeDate = (date: Date) =>
  [String(date.getFullYear()).padStart(4, "0"), ...[date.getMonth() + 1, date.getDate()].map((part) => String(part).padStart(2, "0"))].join("-");

/** Noon, so that it stays the same day when the clocks change. */
const readDate = (date: string) => new Date(`${date}T12:00:00`);

/** From 0 for Monday. */
export const weekdayOf = (date: string) => (readDate(date).getDay() + 6) % 7;

/** Such as "Monday, December 28, 2026". */
export const describeDate = (date: string) => new Intl.DateTimeFormat("en", { dateStyle: "full" }).format(readDate(date));

/** What the program says for a date, without any sets yet. Null for a rest day. */
export function planWorkout({ days, week, numbers }: Program, weekday: number, date: string): WorkoutContent | null {
  const day = days.find(({ id }) => id === week[weekday]);
  return day ? {
    date,
    title: day.title,
    isFinished: false,
    movements: day.movements.map((name, index) => ({ name, plan: numbers[weekday]?.[index] ?? { sets: null, targets: [] }, sets: [] })),
  } : null;
}
