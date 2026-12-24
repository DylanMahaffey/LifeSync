import type { RouteObject } from "react-router";
import { DashboardPage } from "./DashboardPage";
import { ErrorPage } from "./ErrorPage";
import { LandingPage } from "./LandingPage";
import { Layout } from "./Layout";
import { NotFoundPage } from "./NotFoundPage";
import { loadUser, useUser } from "./user";

function Home() {
  return useUser().name === null ? <LandingPage /> : <DashboardPage />;
}

export const routes: RouteObject[] = [
  {
    id: "root",
    loader: loadUser,
    Component: Layout,
    ErrorBoundary: ErrorPage,
    HydrateFallback: () => null, // Shows nothing until the server has said who is signed in.
    children: [
      { index: true, Component: Home },
      { path: "*", Component: NotFoundPage },
    ],
  },
];
