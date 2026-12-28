// @vitest-environment jsdom
import { render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { appRoutes } from "./appRoutes";

const app = { name: "LifeSync Tests", description: "Try things out." };

/** Opens an app that has one page of its own. */
function open(address: string, name: string | null) {
  vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(Response.json({ name, username: name && "ada" }))));
  const routes = appRoutes(app, [{ index: true, element: <p>The app's own page</p> }]);
  return render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [address] })} />);
}

afterEach(() => {
  vi.unstubAllGlobals();
});

test("shows someone who isn't signed in what the app is, and none of its pages", async () => {
  const { unmount } = open("/", null);

  expect((await screen.findByRole("heading", { level: 1 })).textContent).toBe("LifeSync Tests");
  expect(screen.getByRole("main").textContent).toContain("Try things out.");
  expect(screen.queryByText("The app's own page")).toBeNull();
  expect(document.title).toBe("LifeSync Tests");
  unmount();
});

test("puts the app's name above its pages for someone who is signed in", async () => {
  const { unmount } = open("/", "Ada Lovelace");

  await screen.findByText("The app's own page");
  expect(screen.getByRole("link", { name: "LifeSync Tests" }).getAttribute("href")).toBe("/");
  unmount();
});

test("puts the app's name in the title of every page", async () => {
  const { unmount } = open("/no-such-page", null);

  await screen.findByRole("heading", { name: "Page not found" });
  expect(document.title).toBe("Page not found - LifeSync Tests");
  unmount();
});
