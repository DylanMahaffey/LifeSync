import { createContext, useRouteLoaderData, type LoaderFunctionArgs, type MiddlewareFunction } from "react-router";
import { getJson } from "./server";

/** Both are null for someone who isn't signed in. */
type User = { name: string; username: string } | { name: null; username: null };

const userContext = createContext<User>();

/** Runs before the data of each page is loaded, so that every page knows who is signed in. */
export const findUser: MiddlewareFunction = async ({ context }) => {
  context.set(userContext, (await getJson("/api/me")) as User);
};

export function loadUser({ context }: LoaderFunctionArgs) {
  return context.get(userContext);
}

/** Null for someone who isn't signed in. */
export function findUsername(context: LoaderFunctionArgs["context"]) {
  return context.get(userContext).username;
}

/** Reads data that belongs to whoever is signed in. Null when there is nothing at the address, or when nobody is. */
export const getOwnJson = async (context: LoaderFunctionArgs["context"], address: string) =>
  findUsername(context) === null ? null : getJson(address);

export function useUser() {
  return useRouteLoaderData("root") as User;
}
