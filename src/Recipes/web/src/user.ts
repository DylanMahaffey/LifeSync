import { createContext, useRouteLoaderData, type LoaderFunctionArgs, type MiddlewareFunction } from "react-router";
import { getJson } from "./server";

/** The name is null for someone who isn't signed in. */
interface User {
  name: string | null;
}

const userContext = createContext<User>();

/** Runs before the data of each page is loaded, so that every page knows who is signed in. */
export const findUser: MiddlewareFunction = async ({ context }) => {
  context.set(userContext, (await getJson("/api/me")) as User);
};

export function loadUser({ context }: LoaderFunctionArgs) {
  return context.get(userContext);
}

export function isSignedIn(context: LoaderFunctionArgs["context"]) {
  return context.get(userContext).name !== null;
}

export function useUser() {
  return useRouteLoaderData("root") as User;
}
