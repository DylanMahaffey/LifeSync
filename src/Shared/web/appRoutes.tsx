import type { RouteObject } from "react-router";
import { AppContext, type App } from "./app";
import { ErrorPage } from "./ErrorPage";
import { Layout } from "./Layout";
import { NotFoundPage } from "./NotFoundPage";
import { SignedIn } from "./SignedIn";
import { findUser, loadUser } from "./user";

/** Puts an app's own pages, which all need someone to be signed in, between the pages that every app has. */
export function appRoutes(app: App, pages: RouteObject[]): RouteObject[] {
  return [
    {
      id: "root",
      middleware: [findUser],
      loader: loadUser,
      shouldRevalidate: () => true, // Someone can sign out in another tab.
      element: <AppContext value={app}><Layout /></AppContext>,
      errorElement: <AppContext value={app}><ErrorPage /></AppContext>,
      HydrateFallback: () => null, // Shows nothing until the server has said who is signed in.
      children: [
        { Component: SignedIn, children: pages },
        { path: "*", Component: NotFoundPage },
      ],
    },
  ];
}
