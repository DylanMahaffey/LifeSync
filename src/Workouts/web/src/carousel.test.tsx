import { act, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { card, heading, myProgram, open, press, push, savedWeeks, signedIn } from "./testApp";

const legs = { ...push, id: "2", title: "Leg day", movements: ["Squat"] };
const squat = [{ sets: 3, targets: [{ reps: 8, repsTo: 12, seconds: null, weight: 135, inKilograms: false }] }];
const week = [{ weekday: 1, dayId: "1" }, { weekday: 3, dayId: "2", numbers: squat }, { weekday: 5, dayId: "1" }];
const logged = (id: string, date: string, title: string, isFinished = true) => ({ id, date, title, isFinished });

/** What the server answers about a program that started on a Monday, with these workouts. */
const answers = (start = "2026-01-05", ...workouts: ReturnType<typeof logged>[]) => ({
  "/api/days": () => Response.json([push, legs]),
  "/api/program": savedWeeks(start, week),
  "/api/workouts": () => Response.json(workouts),
});

/** The names of what can be pressed on the card in the center. */
const choices = () => [...card().queryAllByRole("button"), ...card().queryAllByRole("link")].map((choice) => choice.getAttribute("aria-label") ?? choice.textContent);
const title = () => card().getByRole("heading").textContent;
const turn = (name: string, times: number) => { Array.from({ length: times }).forEach(() => { press(name); }); };

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) }); // A Wednesday.
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("starts with today, its plan, and what to do with it", async () => {
  open("/", signedIn, answers());
  await heading("Your workouts");

  expect(title()).toBe("Today, Wednesday");
  expect(card().getByText("Leg day")).toBeTruthy();
  expect(card().getByText("Squat: 3 sets of 8-12 at 135 lb")).toBeTruthy();
  expect(choices()).toEqual(["Start session", "Log session"]);
  expect(document.querySelectorAll(".carousel li[aria-current=date]")).toHaveLength(1);
  expect(screen.getByRole("link", { name: "Change your program" }).getAttribute("href")).toBe("/program/w1");
});

test("goes to the days before and after, and says which one it shows", async () => {
  open("/", signedIn, answers());
  await heading("Your workouts");

  turn("Next day", 2);
  expect(title()).toBe("Friday");
  expect(screen.getAllByRole("status").map(({ textContent }) => textContent)).toContain("Friday, Jan 1, 2027: Push A");
  expect(choices()).toEqual(["Change this day"]); // Nothing else to do yet on a future day.

  turn("Previous day", 4);
  expect(title()).toBe("Monday");
  expect(choices()).toEqual(["Log session"]);
  expect(card().getByRole("link", { name: "Log session" }).getAttribute("href")).toBe("/workouts/new?date=2026-12-28");
});

test("shows and corrects what was logged on a past day", async () => {
  open("/", signedIn, answers("2026-01-05", logged("7", "2026-12-28", "Push B"), logged("8", "2026-12-28", "Run")));
  await heading("Your workouts");
  turn("Previous day", 2);

  expect(card().getByText("Done: Push B, Run")).toBeTruthy();
  expect(card().queryByText("Dips")).toBeNull(); // Push A was planned, which isn't what they did.
  expect(choices()).toEqual(["View session: Push B", "Update session: Push B", "View session: Run", "Update session: Run"]);
  expect(card().getByRole("link", { name: "Update session: Run" }).getAttribute("href")).toBe("/workouts/8/edit");
});

test("goes on with a workout that was left open yesterday, on both days", async () => {
  open("/", signedIn, answers("2026-01-05", logged("7", "2026-12-29", "Push B", false)));
  await heading("Your workouts");

  expect(choices()).toEqual(["Continue session: Push B"]);
  press("Previous day");
  expect(choices()).toEqual(["Continue session: Push B"]);
});

test("stops a week from today, and keeps focus on the button", async () => {
  open("/", signedIn, answers());
  await heading("Your workouts");

  const next = screen.getByRole("button", { name: "Next day" });
  next.focus();
  turn("Next day", 9);
  expect(card().getByText("Jan 6, 2027")).toBeTruthy();
  expect(next.getAttribute("aria-disabled")).toBe("true");
  expect(document.activeElement).toBe(next);
  turn("Previous day", 20);
  expect(card().getByText("Dec 23, 2026")).toBeTruthy();
});

test("still goes back a week after the current week was moved to this Monday", async () => {
  open("/", signedIn, answers("2026-12-28", logged("7", "2026-12-24", "Push B")));
  await heading("Your workouts");
  turn("Previous day", 6);

  expect(card().getByText("Done: Push B")).toBeTruthy();
});

/** Someone who switched to their program on Tuesday. */
const switched = {
  ...answers(),
  "/api/program": () => Response.json({ ...myProgram, since: "2026-12-29", weeks: [{ id: "w1", days: week.map((day) => ({ numbers: [], ...day })) }] }),
};

test("doesn't go back to before the current program", async () => {
  open("/", signedIn, switched);
  await heading("Your workouts");
  turn("Previous day", 9);

  expect(card().getByText("Dec 29, 2026")).toBeTruthy();
});

test("still has today when someone switched on a later date, before they flew west", async () => {
  vi.setSystemTime(new Date(2026, 11, 28, 12));
  open("/", signedIn, switched);
  await heading("Your workouts");

  expect(title()).toBe("Today, Monday");
  expect(choices()).toEqual(["Start session", "Log session"]);
  expect(screen.getByRole("button", { name: "Previous day" }).getAttribute("aria-disabled")).toBe("true");
});

test("doesn't say that the current program planned anything before someone switched to it", async () => {
  open("/week", signedIn, switched);
  await heading("This week");

  expect(screen.getByRole("heading", { name: "Monday" }).parentElement?.querySelector(".summary")?.textContent).toBe("Before this program");
  expect(screen.queryByRole("link", { name: "Log session of Monday" })).toBeNull();
});

test("still offers another session, and logging one, after a workout on a rest day", async () => {
  vi.setSystemTime(new Date(2026, 11, 31, 12));
  open("/", signedIn, answers("2026-01-05", logged("7", "2026-12-31", "Run")));
  await heading("Your workouts");

  expect(choices()).toEqual(["View session: Run"]);
  expect(screen.getByRole("link", { name: "Start a different session" }).getAttribute("href")).toBe("/workouts/begin");
  expect(screen.getByRole("link", { name: "Log a session" }).getAttribute("href")).toBe("/workouts/new");
});

test("goes on with an open session from the whole week", async () => {
  open("/week", signedIn, answers("2026-01-05", logged("7", "2026-12-30", "Leg day", false)));
  await heading("This week");

  expect(screen.getByRole("link", { name: "Continue session: Leg day" }).getAttribute("href")).toBe("/workouts/7/log");
  expect(screen.queryByRole("link", { name: "Log session of Wednesday" })).toBeNull();
});

test("follows a swipe, but not the cards that a button scrolls past", async () => {
  open("/", signedIn, answers());
  await heading("Your workouts");
  const list = document.querySelector(".carousel > ol") as HTMLOListElement;
  Array.from(list.children).forEach((each, index) => { Object.defineProperty(each, "offsetLeft", { value: index * 100 }); });
  const scrollTo = (left: number) => {
    list.scrollLeft = left;
    fireEvent.scroll(list);
  };

  card().getByRole("link", { name: "Log session" }).focus();
  scrollTo(640);
  expect(title()).toBe("Tuesday");
  expect(document.activeElement).toBe(list); // The link is on a card that can't be used now.
  expect(screen.getAllByRole("status").map(({ textContent }) => textContent)).toContain("Tuesday, Dec 29, 2026: Rest");
  turn("Next day", 2);
  expect(title()).toBe("Thursday");
  scrollTo(700);
  expect(title()).toBe("Thursday"); // Still on its way.
  scrollTo(800);
  scrollTo(910);
  expect(title()).toBe("Friday");

  press("Next day");
  fireEvent.pointerDown(list); // Someone who swipes takes over from the button.
  scrollTo(700);
  expect(title()).toBe("Today, Wednesday");
});

test.each([
  [new Date(2026, 11, 28, 0, 0), "Today, Monday"],
  [new Date(2027, 0, 3, 23, 59), "Today, Sunday"],
])("starts with today at %s", async (now, name) => {
  vi.setSystemTime(now);
  open("/", signedIn, answers());
  await heading("Your workouts");

  expect(title()).toBe(name);
});

test("goes on to the new day when a page that was left open is looked at again", async () => {
  open("/", signedIn, answers());
  await heading("Your workouts");

  vi.setSystemTime(new Date(2026, 11, 31, 8));
  act(() => { document.dispatchEvent(new Event("visibilitychange")); });
  await waitFor(() => { expect(title()).toBe("Today, Thursday"); }); // The page may only start listening after it is shown, and then catches up.
  press("Previous day");
  expect(title()).toBe("Wednesday");
});

test("shows the whole week, with what was done and what can still be logged", async () => {
  open("/", signedIn, answers("2026-01-05", logged("7", "2026-12-29", "Run")));
  fireEvent.click(await screen.findByRole("link", { name: "View whole week" }));
  await heading("This week");

  const days = screen.getAllByRole("heading", { level: 2 });
  expect(days.map((day) => `${day.textContent}: ${day.parentElement?.querySelector(".summary")?.textContent ?? ""}`)).toEqual([
    "Monday: Push A", "Tuesday: Done: Run", "Today, Wednesday: Leg day", "Thursday: Rest", "Friday: Push A", "Saturday: Rest", "Sunday: Rest",
  ]);
  expect(within(days[0]?.parentElement as HTMLElement).getByText("Dips")).toBeTruthy();
  expect(screen.getByRole("link", { name: "Run" }).getAttribute("href")).toBe("/workouts/7");
  expect(screen.getAllByRole("link", { name: /^Log session/ }).map((link) => link.getAttribute("href"))).toEqual(["/workouts/new?date=2026-12-28", "/workouts/new?date=2026-12-30"]);
  fireEvent.click(screen.getByRole("link", { name: "Back to today" }));
  await heading("Your workouts");
});
