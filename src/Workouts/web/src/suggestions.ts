import { writeDate } from "@lifesync/shared/dates";
import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import type { LoaderFunctionArgs } from "react-router";
import { loadProgram, saveInTurn, waitForSaves } from "./program";

/** Up when every set reached its goal, every time. Down when sets fell short on more than one day. */
export type Suggestion = "Up" | "Down";

interface DaySuggestions {
  weekId: string;
  /** From 1 for Monday to 7 for Sunday. */
  weekday: number;
  /** The day template that the suggestions are for. */
  dayId: string;
  /** In the order of the movements in the day template. Null when there is nothing to suggest. */
  movements: (Suggestion | null)[];
}

/** What the logs of the last finished round say about the current program. The server has the rules, in Progression.cs. */
export interface Suggestions {
  isOn: boolean;
  /** Whether the start page still has to announce them. */
  isNew: boolean;
  /** The first day after the round that they are about. Null without a finished round. */
  roundEnd: string | null;
  /** Only the days with something to change, in the order of the program. */
  days: DaySuggestions[];
}

const address = "/api/program/suggestions";

/** Null when nobody is signed in. Also when they can't be loaded, because every page works without them. */
export async function loadSuggestions(context: LoaderFunctionArgs["context"]) {
  await waitForSaves();
  return (await getOwnJson(context, `${address}?today=${writeDate(new Date())}`).catch(() => null)) as Suggestions | null;
}

export async function loadSuggestedProgram(args: LoaderFunctionArgs) {
  const [program, suggestions] = await Promise.all([loadProgram(args), loadSuggestions(args.context)]);
  return { program, suggestions };
}

/** The suggestions for one day of a week, from 0 for Monday. None when it has another day template by now. */
export const suggestionsFor = (suggestions: Suggestions | null, weekId: string, weekday: number, dayId: string) =>
  suggestions?.days.find((day) => day.weekId === weekId && day.weekday === weekday + 1 && day.dayId === dayId)?.movements ?? [];

export const turnSuggestions = (isOn: boolean) => saveInTurn(() => sendJson("PUT", address, { isOn }));

/** When this can't be saved, the start page just announces them again. */
export const setSuggestionsSeen = (roundEnd: string | null) =>
  saveInTurn(() => sendJson("PUT", `${address}/seen`, { roundEnd })).catch(() => null);
