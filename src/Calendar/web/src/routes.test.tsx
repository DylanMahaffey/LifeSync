import { act, render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

function open(user: { name: string | null; username: string | null }) {
  vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(Response.json(user))));
  render(<RouterProvider router={createMemoryRouter(routes)} />);
}

const setToday = (today: Date) => vi.useFakeTimers({ toFake: ["Date"], now: today });
const readDays = () => screen.getAllByRole("listitem").map((day) => day.textContent);

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("asks someone who isn't signed in to sign in or create an account", async () => {
  open({ name: null, username: null });

  expect(await screen.findByRole("link", { name: "Sign in" })).toBeTruthy();
  expect(screen.getByRole("link", { name: "Create an account" })).toBeTruthy();
  expect(screen.queryByRole("heading", { name: "Your week" })).toBeNull();
  expect(document.title).toBe("LifeSync Calendar");
});

test("shows this week from Monday to Sunday, also when it ends in another year", async () => {
  setToday(new Date(2026, 11, 31, 23, 59));
  open({ name: "Ada Lovelace", username: "ada" });

  await screen.findByRole("heading", { level: 1, name: "Your week" });
  expect(document.title).toBe("Your week - LifeSync Calendar");
  expect(readDays()).toEqual([
    "MondayDec 28, 2026", "TuesdayDec 29, 2026", "WednesdayDec 30, 2026", "Today, ThursdayDec 31, 2026",
    "FridayJan 1, 2027", "SaturdayJan 2, 2027", "SundayJan 3, 2027",
  ]);
  expect(screen.getAllByRole("listitem").filter((day) => day.getAttribute("aria-current") === "date")).toHaveLength(1);
});

test("shows the new week when the page was left open and is looked at again", async () => {
  setToday(new Date(2027, 0, 3, 12));
  open({ name: "Ada Lovelace", username: "ada" });
  await screen.findByRole("heading", { name: "Today, Sunday" });

  setToday(new Date(2027, 0, 4, 12));
  act(() => { document.dispatchEvent(new Event("visibilitychange")); });
  expect(readDays()[0]).toBe("Today, MondayJan 4, 2027");
});
