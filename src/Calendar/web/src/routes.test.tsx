import { act, render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

const ada = { name: "Ada Lovelace", username: "ada" };
const noWorkouts = () => Response.json({ url: "https://workouts.test/", days: [] });

function open(user: { name: string | null; username: string | null }, answer: () => Response | Promise<Response> = noWorkouts) {
  const fetch = vi.fn((address: string) => Promise.resolve(address === "/api/me" ? Response.json(user) : answer()));
  vi.stubGlobal("fetch", fetch);
  render(<RouterProvider router={createMemoryRouter(routes)} />);
  return () => fetch.mock.calls.map(([address]) => address).filter((address) => address !== "/api/me");
}

const setToday = (today: Date) => vi.useFakeTimers({ toFake: ["Date"], now: today });
const readDays = () => screen.getAllByRole("listitem").map((day) => day.textContent);

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("asks someone who isn't signed in to sign in or create an account", async () => {
  const asked = open({ name: null, username: null });

  expect(await screen.findByRole("link", { name: "Sign in" })).toBeTruthy();
  expect(screen.getByRole("link", { name: "Create an account" })).toBeTruthy();
  expect(screen.queryByRole("heading", { name: "Your week" })).toBeNull();
  expect(document.title).toBe("LifeSync Calendar");
  expect(asked()).toEqual([]);
});

test("shows this week from Monday to Sunday, also when it ends in another year", async () => {
  setToday(new Date(2026, 11, 31, 23, 59));
  open(ada);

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
  const asked = open(ada);
  await screen.findByRole("heading", { name: "Today, Sunday" });

  setToday(new Date(2027, 0, 4, 12));
  act(() => { document.dispatchEvent(new Event("visibilitychange")); });
  expect(readDays()[0]).toBe("Today, MondayJan 4, 2027");
  expect(asked()).toEqual(["/api/workouts?from=2026-12-28&today=2027-01-03", "/api/workouts?from=2027-01-04&today=2027-01-04"]);
});

test("shows what was planned and done on each day, with links to the workout app", async () => {
  setToday(new Date(2026, 11, 31, 12));
  const day = (date: string, sessions: unknown[] = [], isBeforeProgram = false) => ({ date, isBeforeProgram, sessions });
  open(ada, () => Response.json({
    url: "https://workouts.test/",
    days: [
      day("2026-12-28", [], true),
      day("2026-12-29", [{ title: "Run", status: "Done", workoutId: "1" }, { title: "Swim", status: "Done", workoutId: "2" }]),
      day("2026-12-30"),
      day("2026-12-31", [{ title: "Pull", status: "Open", workoutId: "3" }]),
      day("2027-01-01", [{ title: "Push", status: "Planned", workoutId: null }]),
      day("2027-01-02"),
      day("2027-01-03"),
    ],
  }));

  await screen.findByRole("link", { name: "Run" });
  expect(readDays()).toEqual([
    "MondayDec 28, 2026Nothing logged", "TuesdayDec 29, 2026Done: RunDone: Swim", "WednesdayDec 30, 2026Rest",
    "Today, ThursdayDec 31, 2026Not finished: Pull", "FridayJan 1, 2027Planned: Push", "SaturdayJan 2, 2027Rest", "SundayJan 3, 2027Rest",
  ]);
  expect(screen.getAllByRole("link").map((link) => link.getAttribute("href")).filter((address) => address?.startsWith("https://workouts.test/"))).toEqual([
    "https://workouts.test/workouts/1", "https://workouts.test/workouts/2", "https://workouts.test/workouts/3/log", "https://workouts.test/week",
  ]);
  expect(screen.getByRole("status").textContent).toBe("");
});

test.each([
  ["someone who never used the workout app", noWorkouts, "once you plan them"],
  ["someone who has to sign in again", () => new Response(null, { status: 401 }), "until you sign in again"],
  ["someone whose device has a wrong date", () => Response.json({ errors: { today: ["Check the date on your device."] } }, { status: 400 }), "Check the date on your device."],
  ["a workout app that doesn't answer", () => new Response(null, { status: 502 }), "can't be shown right now"],
  ["a server that can't be reached", () => Promise.reject(new TypeError("Failed to fetch")), "can't be shown right now"],
  ["a slow workout app", () => new Promise<Response>(() => undefined), "Loading your workouts"],
])("still shows the week to %s", async (_, answer, message) => {
  open(ada, answer);

  expect(await screen.findByText(message, { exact: false })).toBeTruthy();
  expect(readDays()).toHaveLength(7);
  expect(screen.queryByText("Rest")).toBeNull();
});
