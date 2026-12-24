import { useRouteLoaderData } from "react-router";

/** The name is null for someone who isn't signed in. */
interface User {
  name: string | null;
}

export async function loadUser() {
  const response = await fetch("/api/me");
  if (!response.ok) {
    throw new Error(`The server answered ${String(response.status)}.`);
  }

  return (await response.json()) as User;
}

export function useUser() {
  return useRouteLoaderData("root") as User;
}
