import { readReason } from "@lifesync/shared/server";
import { useEffect, useState } from "react";

/** What someone logged in the workout app, or only planned. */
export interface Session {
  title: string;
  /** Open means that they began it, and didn't finish it yet. */
  status: "Planned" | "Open" | "Done";
  /** Null when it is only planned. */
  workoutId: string | null;
}

export interface SessionDay {
  date: string;
  /** Whether nobody knows what was planned, because the current program doesn't count yet on this date. */
  isBeforeProgram: boolean;
  /** Empty for a rest day. */
  sessions: Session[];
}

export interface Workouts {
  /** The address of the workout app, which ends in a slash. */
  url: string;
  /** From Monday to Sunday. Empty for someone who never signed in to the workout app. */
  days: SessionDay[];
}

/** The reason is why the workout app refused to answer, such as a wrong date on the device. */
type Answer = Workouts | { reason: string } | "signed out" | "unavailable";

async function load(monday: string, today: string): Promise<Answer> {
  try {
    const response = await fetch(`/api/workouts?from=${monday}&today=${today}`);
    return response.ok ? (await response.json()) as Workouts
      : response.status === 400 ? { reason: await readReason(response) }
      : response.status === 401 ? "signed out"
      : "unavailable";
  } catch {
    return "unavailable";
  }
}

/** The workouts of the week that starts on a Monday. The week itself doesn't wait for them, because the workout app can be slow. */
export function useWorkouts(monday: string, today: string): Answer | "loading" {
  const [loaded, setLoaded] = useState<{ monday: string; today: string; answer: Answer }>();
  useEffect(() => {
    let isCurrent = true;
    void load(monday, today).then((answer) => {
      if (isCurrent) {
        setLoaded({ monday, today, answer });
      }
    });
    return () => { isCurrent = false; };
  }, [monday, today]);
  return loaded?.monday === monday && loaded.today === today ? loaded.answer : "loading";
}

/** The page in the workout app to go on with a session, to look at it, or to see it in its week. */
export const sessionAddress = (url: string, { status, workoutId }: Session) =>
  url + (workoutId === null ? "week" : status === "Open" ? `workouts/${workoutId}/log` : `workouts/${workoutId}`);
