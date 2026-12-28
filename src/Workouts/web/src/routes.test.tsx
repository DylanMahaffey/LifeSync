import { render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

function open(user: { name: string | null; username: string | null }) {
  vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(Response.json(user))));
  render(<RouterProvider router={createMemoryRouter(routes)} />);
}

afterEach(() => {
  vi.unstubAllGlobals();
});

test("asks someone who isn't signed in to sign in or create an account", async () => {
  open({ name: null, username: null });

  expect(await screen.findByRole("link", { name: "Sign in" })).toBeTruthy();
  expect(screen.getByRole("link", { name: "Create an account" })).toBeTruthy();
  expect(screen.queryByText("You don't have any workouts yet.")).toBeNull();
  expect(document.title).toBe("LifeSync Workouts");
});

test("shows someone who is signed in their empty dashboard", async () => {
  open({ name: "Ada Lovelace", username: "ada" });

  await screen.findByRole("heading", { level: 1, name: "Your workouts" });
  expect(screen.getByText("You don't have any workouts yet.")).toBeTruthy();
  expect(screen.getByRole("button", { name: "Sign out" })).toBeTruthy();
  expect(document.title).toBe("Your workouts - LifeSync Workouts");
});
