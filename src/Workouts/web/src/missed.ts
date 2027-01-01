import { addDays } from "@lifesync/shared/dates";
import { sendJson } from "@lifesync/shared/server";
import { useState } from "react";
import { flushSync } from "react-dom";
import { saveInTurn, type Program } from "./program";
import { findSessions } from "./sessions";
import type { WorkoutSummary } from "./workouts";

/** How many days back a missed session is asked about. */
export const daysBack = 14;

/**
 * The past days that had a planned workout, with nothing logged or begun on them, and that weren't skipped. The oldest
 * comes first. Someone who never switched programs may have just made theirs, so only the days since their first workout
 * count. SessionEndpoints.cs in src/Workouts counts from the same day, so change both together. The program has no older
 * versions, so a past day counts when it has a workout now, also when it was added later.
 */
export function findMissed(program: Program, workouts: WorkoutSummary[], today: string) {
  const first = program.since ?? workouts.at(-1)?.date; // The newest workout comes first.
  return first === undefined ? [] : Array.from({ length: daysBack }, (_, index) => addDays(today, index - daysBack))
    .filter((date) => date >= first && (program.skippedUntil === null || date > program.skippedUntil))
    .filter((date) => {
      const { planned, done, open } = findSessions(program, workouts, date, today);
      return planned && done.length === 0 && !open;
    });
}

/** Skips the missed sessions of a day and of every day before it. Returns what went wrong, or null. */
async function sendSkip(until: string) {
  try {
    const response = await saveInTurn(() => sendJson("PUT", "/api/program/skipped", { until }));
    return response.ok ? null
      : response.status === 401 ? "Nothing was skipped, because you've been signed out. Sign in again in another tab, then try again here."
      : "Nothing was skipped. Try again in a moment.";
  } catch {
    return "Nothing was skipped, because the server can't be reached. Check your connection and try again.";
  }
}

/** For the buttons that skip. When that fails, focus moves to the message, which the page has to show in this place. */
export function useSkip(place: string, onSkipped: (until: string) => void | Promise<void>) {
  const [failure, setFailure] = useState("");
  const [skipping, setSkipping] = useState(false);
  const skip = async (until: string) => {
    setFailure("");
    setSkipping(true);
    const problem = await sendSkip(until);
    if (problem === null) {
      await onSkipped(until);
      setSkipping(false);
    } else {
      flushSync(() => { setFailure(problem); setSkipping(false); });
      document.querySelector<HTMLElement>(`${place} [role=alert]`)?.focus();
    }
  };
  return { failure, skipping, skip: (until: string) => { void skip(until); } };
}
