import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

const ada = { name: "Ada Lovelace", username: "ada" };
const noWorkouts = () => Response.json({ url: "https://workouts.test/", days: [] });

function open(user: { name: string | null; username: string | null }, answer: () => Response | Promise<Response> = noWorkouts, path = "/") {
  const fetch = vi.fn((address: string) => Promise.resolve(address === "/api/me" ? Response.json(user)
    : address.startsWith("/api/google/events") ? Response.json({ status: "NotConnected", events: [] })
    : answer()));
  vi.stubGlobal("fetch", fetch);
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />);
  return () => fetch.mock.calls.map(([address]) => address).filter((address) => address.startsWith("/api/workouts"));
}

const setToday = (today: Date) => vi.useFakeTimers({ toFake: ["Date"], now: today });
const day = (date: string, sessions: unknown[] = [], isBeforeProgram = false) => ({ date, isBeforeProgram, sessions });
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

test("moves to the next and the previous week, and back to this one", async () => {
  setToday(new Date(2026, 11, 31, 12));
  const asked = open(ada);
  await screen.findByRole("heading", { name: "Your week" });
  expect(screen.queryByRole("link", { name: "This week" })).toBeNull();

  const moveTo = async (link: string, heading: string) => {
    fireEvent.click(screen.getByRole("link", { name: link }));
    const found = await screen.findByRole("heading", { level: 1, name: heading });
    expect(document.activeElement).toBe(found); // So that someone who can't see the page hears which week it is.
  };
  await moveTo("Next week", "Week of Jan 4, 2027");
  expect(document.title).toBe("Week of Jan 4, 2027 - LifeSync Calendar");
  expect([readDays()[0], readDays()[6]]).toEqual(["MondayJan 4, 2027", "SundayJan 10, 2027"]);
  expect(screen.getAllByRole("listitem").some((item) => item.hasAttribute("aria-current"))).toBe(false);
  await moveTo("Next week", "Week of Jan 11, 2027");
  await moveTo("This week", "Your week");
  await moveTo("Previous week", "Week of Dec 21, 2026");
  await moveTo("Next week", "Your week");
  expect(screen.queryByRole("link", { name: "This week" })).toBeNull();
  expect(asked()).toEqual(["2026-12-28", "2027-01-04", "2027-01-11", "2026-12-28", "2026-12-21", "2026-12-28"]
    .map((monday) => `/api/workouts?from=${monday}&today=2026-12-31`));
});

test("doesn't show the workouts of one week in another when its answer comes late", async () => {
  setToday(new Date(2026, 11, 31, 12));
  const answers: ((answer: Response) => void)[] = [];
  open(ada, () => new Promise<Response>((resolve) => { answers.push(resolve); }));
  fireEvent.click(await screen.findByRole("link", { name: "Next week" }));
  await screen.findByRole("heading", { name: "Week of Jan 4, 2027" });

  const answerWith = (title: string, date: string) =>
    Response.json({ url: "https://workouts.test/", days: [day(date, [{ title, status: "Done", workoutId: "1" }])] });
  answers[1]?.(answerWith("Newer", "2027-01-04"));
  await screen.findByRole("link", { name: "Newer" });
  await act(async () => {
    answers[0]?.(answerWith("Older", "2026-12-28"));
    await new Promise((resolve) => { setTimeout(resolve); });
  });
  expect(screen.getByRole("link", { name: "Newer" })).toBeTruthy();
});

test("only links to what the workout app can show of another week", async () => {
  setToday(new Date(2026, 11, 31, 12));
  open(ada, () => Response.json({
    url: "https://workouts.test/",
    days: [
      day("2026-12-21", [{ title: "Run", status: "Done", workoutId: "1" }]),
      day("2026-12-22", [{ title: "Push", status: "Planned", workoutId: null }]),
    ],
  }), "/weeks/2026-12-21");

  expect(await screen.findByRole("link", { name: "Run" })).toBeTruthy();
  expect(readDays()[1]).toBe("TuesdayDec 22, 2026Planned: Push");
  expect(screen.queryByRole("link", { name: "Push" })).toBeNull();
});

test.each([
  ["2027-01-06", "Week of Jan 4, 2027"],
  ["2026-12-30", "Your week"],
  ["2000-01-03", "Week of Jan 3, 2000"],
  ["2027-12-31", "Week of Dec 27, 2027"],
])("shows the week that %s is in", async (date, heading) => {
  setToday(new Date(2026, 11, 31, 12));
  open(ada, noWorkouts, `/weeks/${date}`);
  expect(await screen.findByRole("heading", { level: 1, name: heading })).toBeTruthy();
});

test.each(["soon", "2026-02-30", "2000-01-02", "2028-01-03"])("doesn't find a week for %s", async (date) => {
  setToday(new Date(2026, 11, 31, 12));
  const asked = open(ada, noWorkouts, `/weeks/${date}`);
  expect(await screen.findByRole("heading", { level: 1, name: "Page not found" })).toBeTruthy();
  expect(asked()).toEqual([]);
});

test("shows weeks up to 365 days ahead", async () => {
  setToday(new Date(2027, 0, 3, 12));
  open(ada, noWorkouts, "/weeks/2028-01-03");
  expect(await screen.findByRole("heading", { level: 1, name: "Week of Jan 3, 2028" })).toBeTruthy();
  cleanup();

  setToday(new Date(2027, 0, 2, 12));
  open(ada, noWorkouts, "/weeks/2028-01-03");
  expect(await screen.findByRole("heading", { level: 1, name: "Page not found" })).toBeTruthy();
});

test("offers no week that the workout app refuses", async () => {
  setToday(new Date(2026, 11, 31, 12));
  open(ada, noWorkouts, "/weeks/2000-01-03");
  expect(await screen.findByRole("link", { name: "Next week" })).toBeTruthy();
  expect(screen.queryByRole("link", { name: "Previous week" })).toBeNull();
  cleanup();

  open(ada, noWorkouts, "/weeks/2027-12-27");
  expect(await screen.findByRole("link", { name: "Previous week" })).toBeTruthy();
  expect(screen.queryByRole("link", { name: "Next week" })).toBeNull();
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
