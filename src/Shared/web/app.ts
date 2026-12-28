import { createContext, useContext } from "react";

/** What the pages that every app has say about the app that they are in. */
export interface App {
  /** Shown on every page and in the browser tab. */
  name: string;
  /** What people can do with it, for those who aren't signed in yet. */
  description: string;
}

export const AppContext = createContext<App | null>(null);

export function useApp() {
  const app = useContext(AppContext);
  if (!app) {
    throw new Error("The page isn't inside an AppContext.");
  }

  return app;
}
