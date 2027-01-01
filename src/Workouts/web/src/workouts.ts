import { addDays } from "@lifesync/shared/dates";
import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import { redirect, type LoaderFunctionArgs } from "react-router";
import { loadGoal } from "./goal";
import { draftNew, draftPlanned, type LogDraft } from "./logging";
import { noNumbers, type Numbers, type Target } from "./numbers";
import { findDay, findPlace, loadProgram, loadSchedule, type Program } from "./program";
import { loadLatestProgress } from "./progress";
import { loadSuggestions } from "./suggestions";
import { loadRecentWeights } from "./weight";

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

export async function loadDashboard(args: LoaderFunctionArgs) {
  const [start, suggestions, goalState, weightState, progress] = await Promise.all([
    loadStart(args),
    loadSuggestions(args.context),
    loadGoal(args).catch(() => null), // The start page works without it, and without the weights or the progress.
    loadRecentWeights(args).catch(() => null),
    loadLatestProgress(args.context).catch(() => null),
  ]);
  return { ...start, suggestions, goalState, weightState, progress };
}

/** A workout, or null when there is no such one, and the unit to show its weights in. */
export async function loadWorkout({ context, params }: LoaderFunctionArgs) {
  const [saved, { usesKilograms }] = await Promise.all([getOwnJson(context, address(params["id"] ?? "")), loadSchedule(context)]);
  return { saved: saved as Workout | null, usesKilograms };
}

/** What someone did the last time they did a movement. */
export interface LastTime {
  name: string;
  date: string;
  sets: Target[];
}

/** Only an open workout can be logged set by set. It also opens when what was done last time can't be loaded. */
export async function loadOpenWorkout(args: LoaderFunctionArgs) {
  const [loaded, lastTimes] = await Promise.all([loadWorkout(args), getOwnJson(args.context, "/api/workouts/last").catch(() => null)]);
  return loaded.saved?.workout.isFinished ? redirect(`/workouts/${loaded.saved.id}`) : { ...loaded, lastTimes: (lastTimes ?? []) as LastTime[] };
}

/**
 * Someone who begins a workout while another is still open gets that one back. Sending a finished one again with the same ID
 * replaces it, instead of adding it twice.
 */
export const addWorkout = (id: string, workout: WorkoutContent) => sendJson("POST", "/api/workouts", { id, workout });

export const saveWorkout = ({ id, updatedAtUtc }: SavedWorkout, workout: WorkoutContent) =>
  sendJson("PUT", address(id), { updatedAtUtc, workout });

export const deleteWorkout = (id: string) => fetch(address(id), { method: "DELETE" });

/**
 * A day template with its numbers from the program, without any sets yet. When it is on more than one day of the program,
 * the numbers are those of this date, or else of the last one before it. It has none when it isn't in the program, such as
 * on a date that was changed to it. Null when there is no such template.
 */
export function planWorkout(program: Program, dayId: string, date: string): WorkoutContent | null {
  const day = program.days.find(({ id }) => id === dayId);
  const length = program.weeks.length * 7;
  const place = findPlace(program, date);
  const planned = Array.from({ length }, (_, daysAgo) => findDay(program, (place - daysAgo + length) % length))
    .find((plannedDay) => plannedDay?.dayId === dayId);
  return day ? {
    date,
    title: day.title,
    isFinished: false,
    movements: day.movements.map((name, index) => ({ name, plan: planned?.numbers[index] ?? noNumbers, sets: [] })),
  } : null;
}

export const emptyWorkout = (date: string): WorkoutContent => ({ date, title: "Workout", isFinished: false, movements: [] });

/** A workout as it is being filled in. */
export interface WorkoutDraft {
  title: string;
  movements: LogDraft[];
}

/**
 * What the form for a finished workout can fill in: each day of the program, each date that was changed, each day template,
 * and an empty workout. The templates get the numbers of this date.
 */
export function draftWorkouts(program: Program, date: string) {
  const workouts: Record<string, WorkoutDraft> = { empty: { title: emptyWorkout("").title, movements: [draftNew()] } };
  const addDraft = (key: string, dayId: string, plannedOn: string) => {
    const planned = planWorkout(program, dayId, plannedOn);
    if (planned) {
      workouts[key] = { title: planned.title, movements: planned.movements.map(draftPlanned) };
    }
  };
  const keyOf = (place: number) => `place-${String(place)}`;
  program.weeks.flatMap(({ days }) => days).forEach(({ dayId }, place) => { addDraft(keyOf(place), dayId, addDays(program.start, place)); });
  program.changedDates.forEach((changed) => { addDraft(changed.date, changed.dayId, changed.date); });
  program.days.forEach(({ id }) => { addDraft(id, id, date); });
  const hasDays = program.days.length > 0;
  return {
    workouts,
    findKey: (day: string) => !hasDays ? "empty"
      : program.changedDates.some((changed) => changed.date === day) ? day
      : keyOf(findPlace(program, day)),
    choices: hasDays ? { ...Object.fromEntries(program.days.map(({ id, title }) => [id, title])), empty: "Empty workout" } : undefined,
  };
}
