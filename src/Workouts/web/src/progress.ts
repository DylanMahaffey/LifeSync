import { getOwnJson } from "@lifesync/shared/user";
import type { LoaderFunctionArgs } from "react-router";
import { describeNumbers, type Target } from "./numbers";

/** The best set of a movement in one workout. The server has the rule, in src/Workouts/BestSet.cs. */
export interface TimeDone {
  workoutId: string;
  /** Such as 2026-12-28. */
  date: string;
  set: Target;
}

export interface ProgressList {
  usesKilograms: boolean;
  /** The first one is the first movement of the newest finished workout. */
  movements: { id: string; name: string; last: TimeDone }[];
}

export interface MovementProgress {
  id: string;
  name: string;
  usesKilograms: boolean;
  best: TimeDone;
  /** The newest time comes first. */
  times: TimeDone[];
}

type Context = LoaderFunctionArgs["context"];

/** Null when nobody is signed in. */
export const loadProgressList = async ({ context }: { context: Context }) => (await getOwnJson(context, "/api/progress")) as ProgressList | null;

const loadMovement = async (context: Context, id: string) =>
  (await getOwnJson(context, `/api/progress/${encodeURIComponent(id)}`)) as MovementProgress | null;

/** Null when the person never did such a movement. */
export const loadProgress = ({ context, params }: LoaderFunctionArgs) => loadMovement(context, params["id"] ?? "");

/** What the start page shows: the first movement of the newest finished workout. Null when there is none yet. */
export async function loadLatestProgress(context: Context) {
  const latest = (await loadProgressList({ context }))?.movements[0];
  return latest ? loadMovement(context, latest.id) : null;
}

/** Such as "8 reps at 135 lb". */
export const describeSet = ({ set }: TimeDone, usesKilograms: boolean) => describeNumbers({ sets: null, targets: [set] }, usesKilograms);
