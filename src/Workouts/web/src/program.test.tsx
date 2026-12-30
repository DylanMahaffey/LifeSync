import { act, fireEvent, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { field, heading, open, push, savedProgram, sent, signedIn, signedOut, type } from "./testApp";

const legs = { ...push, id: "2", title: "Leg day", movements: ["Squat"] };
const days = () => Response.json([push, legs]);
const week = savedProgram({ weekday: 1, dayId: "1" }, { weekday: 3, dayId: "2" }, { weekday: 5, dayId: "1" });
const planned = { "/api/days": days, "/api/program": week };

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) }); // A Wednesday.
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

const weekOnStartPage = () => within(screen.getAllByRole("list")[0] as HTMLElement).getAllByRole("heading")
  .map((day) => `${day.textContent}: ${day.nextElementSibling?.textContent ?? ""}`);

test("starts with this week, and lists the movements of today only", async () => {
  open("/", signedIn, planned);
  await heading("Your workouts");

  expect(weekOnStartPage()).toEqual(["Monday: Push A", "Tuesday: Rest", "Today, Wednesday: Leg day", "Thursday: Rest", "Friday: Push A", "Saturday: Rest", "Sunday: Rest"]);
  expect(screen.getByRole("heading", { name: "Today, Wednesday" }).closest("li")?.getAttribute("aria-current")).toBe("date");
  expect(screen.getByText("Squat")).toBeTruthy();
  expect(screen.queryByText("Dips")).toBeNull();
  expect(screen.getByRole("link", { name: "Change your program" }).getAttribute("href")).toBe("/program/w1");
});

test("shows the numbers of today's movements", async () => {
  const numbers = [{ sets: 3, targets: [{ reps: 8, repsTo: 12, seconds: null, weight: 135, inKilograms: false }] }, { sets: null, targets: [] }, { sets: 2, targets: [] }];
  open("/", signedIn, { "/api/program": savedProgram({ weekday: 3, dayId: "1", numbers }) });

  const today = (await screen.findByRole("heading", { name: "Today, Wednesday" })).closest("li") as HTMLElement;
  expect(within(today).getAllByRole("listitem").map(({ textContent }) => textContent)).toEqual(["Bench Press: 3 sets of 8-12 at 135 lb", "Dips", "Pushups: 2 sets"]);
});

test.each([
  [new Date(2026, 11, 28, 0, 0), "Today, Monday"],
  [new Date(2027, 0, 3, 23, 59), "Today, Sunday"],
])("marks today at %s", async (now, name) => {
  vi.setSystemTime(now);
  open("/", signedIn, planned);

  expect(await screen.findByRole("heading", { level: 2, name })).toBeTruthy();
  expect(screen.getAllByRole("heading", { name: /^Today/ })).toHaveLength(1);
});

test("marks the new day when a page that was left open is looked at again", async () => {
  open("/", signedIn, planned);
  await screen.findByRole("heading", { name: "Today, Wednesday" });

  vi.setSystemTime(new Date(2026, 11, 31, 8));
  act(() => { document.dispatchEvent(new Event("visibilitychange")); });
  expect(await screen.findByRole("heading", { name: "Today, Thursday" })).toBeTruthy();
  expect(screen.getByRole("heading", { name: "Wednesday" })).toBeTruthy();
});

test("offers to create a program when there is none", async () => {
  open("/", signedIn);
  await heading("Your workouts");

  expect(screen.getByRole("link", { name: "Set up your program" }).getAttribute("href")).toBe("/program/w1");
  expect(screen.queryByRole("heading", { level: 2 })).toBeNull();
});

test("asks nothing about the program of someone who isn't signed in", async () => {
  open("/program", signedOut);

  expect(await screen.findByRole("link", { name: "Sign in" })).toBeTruthy();
  expect(vi.mocked(fetch).mock.calls.map(([address]) => address)).toEqual(["/api/me"]);
});

test("asks for a day template before the week can be filled in", async () => {
  open("/program", signedIn, { "/api/days": () => Response.json([]) });
  await heading("My program");

  expect(screen.queryByLabelText("Monday")).toBeNull();
  expect(screen.getByRole("link", { name: "Create a day template" })).toBeTruthy();
});

test("saves a choice right away, and a rest day too", async () => {
  open("/program", signedIn, { ...planned, "/api/program/weeks/w1/2": () => new Response(null, { status: 204 }), "/api/program/weeks/w1/1": () => new Response(null, { status: 204 }) });
  await heading("My program");
  expect([field("Monday").value, field("Tuesday").value, field("Wednesday").value]).toEqual(["1", "", "2"]);

  type("Tuesday", "2");
  expect(await screen.findByText("Saved. Tuesday is now Leg day.")).toBeTruthy();
  expect(sent("PUT")).toEqual(["/api/program/weeks/w1/2", { dayId: "2" }]);

  type("Monday", "");
  expect(await screen.findByText("Saved. Monday is now Rest.")).toBeTruthy();
  expect(vi.mocked(fetch).mock.calls.at(-1)).toEqual(["/api/program/weeks/w1/1", { method: "DELETE" }]);
  expect(field("Tuesday").value).toBe("2");
});

test("saves quick choices one after the other, and shows them on the start page", async () => {
  const answers: (() => void)[] = [];
  open("/program/w1", signedIn, planned);
  await heading("My program");
  const usual = vi.mocked(fetch).getMockImplementation();
  vi.mocked(fetch).mockImplementation((address, request) => address === "/api/program/weeks/w1/2"
    ? new Promise((done) => { answers.push(() => { done(new Response(null, { status: 204 })); }); })
    : usual?.(address, request) ?? Promise.reject(new Error()));

  type("Tuesday", "1");
  type("Tuesday", "2");
  fireEvent.click(screen.getByRole("link", { name: "LifeSync Workouts" }));
  await vi.waitFor(() => { expect(answers).toHaveLength(1); });
  const reads = () => vi.mocked(fetch).mock.calls.filter(([address, request]) => typeof address === "string" && address.startsWith("/api/program") && !address.includes("suggestions") && !request).length;
  expect(reads()).toBe(1);

  answers[0]?.();
  await vi.waitFor(() => { expect(answers).toHaveLength(2); });
  expect(reads()).toBe(1); // The start page waits for both.
  answers[1]?.();
  await heading("Your workouts");
  expect(reads()).toBe(2);
});

test.each([
  [404, "Monday wasn't changed, because that day template or this week has been deleted."],
  [401, "Monday wasn't changed, because you've been signed out."],
  [500, "Monday wasn't changed. Try again in a moment."],
])("goes back to what is saved when the server answers %i", async (status, message) => {
  open("/program", signedIn, { ...planned, "/api/program/weeks/w1/1": () => new Response(null, { status }) });
  await heading("My program");
  type("Monday", "2");

  await vi.waitFor(() => { expect(field("Monday").getAttribute("aria-invalid")).toBe("true"); });
  expect(document.getElementById("Monday-error")?.textContent).toContain(message);
  expect(field("Monday").value).toBe("1");
  expect(document.title).toBe("Error: My program - LifeSync Workouts");
});

test("says so when the server can't be reached, and removes the message after the next try", async () => {
  let reachable = false;
  open("/program", signedIn, { ...planned, "/api/program/weeks/w1/1": () => {
    if (!reachable) {
      throw new TypeError("Failed to fetch");
    }

    return new Response(null, { status: 204 });
  } });
  await heading("My program");
  type("Monday", "2");
  await vi.waitFor(() => { expect(document.getElementById("Monday-error")?.textContent).toContain("can't be reached"); });

  reachable = true;
  type("Monday", "2");
  expect(await screen.findByText("Saved. Monday is now Leg day.")).toBeTruthy();
  expect(document.getElementById("Monday-error")).toBeNull();
  expect(field("Monday").value).toBe("2");
});

test.each([
  [week, "It is in your program on Monday and Friday. Those become rest days."],
  [savedProgram({ weekday: 7, dayId: "1" }), "It is in your program on Sunday. That becomes a rest day."],
])("warns before deleting a day template that is in the week", async (program, warning) => {
  open("/days/1/delete", signedIn, { "/api/program": program });
  await heading("Delete Push A?");

  expect(screen.getByText(warning)).toBeTruthy();
  expect(screen.getByText("Any sets, reps and weights that you set for it are deleted too.")).toBeTruthy();
});
