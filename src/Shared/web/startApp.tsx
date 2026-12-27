import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { createBrowserRouter, type RouteObject } from "react-router";
import { RouterProvider } from "react-router/dom";

/** Shows an app in the element that its index.html has for it. */
export function startApp(routes: RouteObject[]) {
  const root = document.getElementById("root");
  if (!root) {
    throw new Error("index.html has no element with the ID root.");
  }

  createRoot(root).render(
    <StrictMode>
      <RouterProvider router={createBrowserRouter(routes)} />
    </StrictMode>,
  );
}
