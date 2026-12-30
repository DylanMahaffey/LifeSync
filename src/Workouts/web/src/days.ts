import { sendJson } from "@lifesync/shared/server";
import { getOwnJson } from "@lifesync/shared/user";
import { useRouteLoaderData, type LoaderFunctionArgs } from "react-router";
import { knownMovements } from "./movements";

/** What someone can fill in. The limits are the same as in src/Workouts/DayInput.cs. Change both together. */
export interface DayContent {
  title: string;
  movements: string[];
}

export const longestTitle = 100;
export const longestMovement = 100;
export const mostMovements = 100;

/** A workout day that can be used again. */
export interface Day extends DayContent {
  id: string;
  /** Says which version this is, so that an edit can't replace a newer one. */
  updatedAtUtc: string;
}

const address = (id: string) => `/api/days/${encodeURIComponent(id)}`;

/** Null when nobody is signed in. */
export const loadDays = async ({ context }: LoaderFunctionArgs) => (await getOwnJson(context, "/api/days")) as Day[] | null;

/** Null when there is no such day, or when it is someone else's. */
export const loadDay = async ({ context, params }: LoaderFunctionArgs) =>
  (await getOwnJson(context, address(params["id"] ?? ""))) as Day | null;

/** Only the app's own list if the person's movements can't be loaded, so that the form still opens. */
export async function loadMovements({ context }: LoaderFunctionArgs) {
  const used = await getOwnJson(context, "/api/movements").catch(() => null);
  return knownMovements((used ?? []) as string[]);
}

export const useMovements = () => useRouteLoaderData("movements") as string[];

/** Sending a day again with the same ID replaces it, instead of adding it twice. */
export const addDay = (id: string, day: DayContent) => sendJson("POST", "/api/days", { id, day });

/** Replaces the version that was opened for editing. */
export const editDay = ({ id, updatedAtUtc }: Day, day: DayContent) => sendJson("PUT", address(id), { updatedAtUtc, day });

/** What a list to choose a day template from shows. The first choice is for none of them. */
export const dayChoices = (none: string, days: Day[]): Record<string, string> =>
  ({ "": none, ...Object.fromEntries(days.map(({ id, title }) => [id, title])) });

export const deleteDay = (id: string) => fetch(address(id), { method: "DELETE" });
