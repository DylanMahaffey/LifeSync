import { act, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { field, heading, open, press, push, savedProgram, savedWeeks, sent, signedIn, type } from "./testApp";

const legs = { ...push, id: "2", title: "Leg day", movements: ["Squat"] };
const none = { sets: null, targets: [] };
const threeSets = [{ sets: 3, targets: [] }, none, none];
const weeks = [[{ weekday: 1, dayId: "1" }], [{ weekday: 3, dayId: "1", numbers: threeSets }], [{ weekday: 3, dayId: "2" }]];

/** Three weeks, that today is in the second one of. */
const program = { "/api/days": () => Response.json([push, legs]), "/api/program": savedWeeks("2026-12-21", ...weeks) };

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) }); // A Wednesday.
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("starts with the current week", async () => {
  open("/", signedIn, program);
  await heading("Your workouts");

  expect(screen.getByText("Week 2 of 3")).toBeTruthy();
  const today = within(screen.getByRole("heading", { name: "Today, Wednesday" }).closest("li") as HTMLElement);
  expect(today.getByText("Bench Press: 3 sets")).toBeTruthy();
  expect(screen.getAllByText("Rest")).toHaveLength(6);
});

test.each([
  [new Date(2027, 0, 3, 23, 59), "Week 2 of 3"],
  [new Date(2027, 0, 4, 0, 0), "Week 3 of 3"],
  [new Date(2027, 0, 11), "Week 1 of 3"],
])("moves on every Monday, and starts over after the last week, at %s", async (now, week) => {
  vi.setSystemTime(now);
  open("/", signedIn, program);

  expect(await screen.findByText(week)).toBeTruthy();
});

test("says nothing about weeks when there is only one", async () => {
  open("/", signedIn, { "/api/program": savedProgram({ weekday: 1, dayId: "1" }) });
  await heading("Your workouts");
  expect(screen.queryByText(/^Week /)).toBeNull();

  fireEvent.click(screen.getByRole("link", { name: "Change your program" }));
  await heading("Your program");
  expect(screen.queryByRole("navigation")).toBeNull();
  expect(screen.queryByRole("link", { name: /^Delete week/ })).toBeNull();
  expect(screen.queryByRole("button", { name: "Make this the current week" })).toBeNull();
});

test("still has a program in a week of only rest days", async () => {
  open("/", signedIn, { "/api/program": savedWeeks("2026-12-28", [], [{ weekday: 1, dayId: "1" }]) });
  await heading("Your workouts");

  expect(screen.getAllByText("Rest")).toHaveLength(7);
  expect(screen.queryByRole("link", { name: "Create a program" })).toBeNull();
});

test("shows one week at a time, first the current one", async () => {
  open("/program", signedIn, { ...program, "/api/program/weeks/w3/1": () => new Response(null, { status: 204 }) });
  await heading("Your program: week 2");
  expect(screen.getByRole("heading", { name: "Week 2 of 3, the current week" })).toBeTruthy();
  const links = within(screen.getByRole("navigation", { name: "Weeks" })).getAllByRole("link");
  expect(links.map((link) => [link.textContent, link.getAttribute("aria-current")])).toEqual([["Week 1", null], ["Week 2 (now)", "page"], ["Week 3", null]]);
  expect([field("Monday").value, field("Wednesday").value]).toEqual(["", "1"]);

  fireEvent.click(screen.getByRole("link", { name: "Week 3" }));
  await heading("Your program: week 3");
  expect(field("Wednesday").value).toBe("2");
  type("Monday", "1");
  expect(await screen.findByText("Saved. Monday is now Push A.")).toBeTruthy();
  expect(sent("PUT")).toEqual(["/api/program/weeks/w3/1", { dayId: "1" }]);
});

test("adds a week after the choices before it are saved, and opens it", async () => {
  const saved: string[] = [];
  let finishChoice = () => { /* Set when the choice is sent. */ };
  open("/program/w1", signedIn, { ...program, "/api/program": () => savedWeeks("2026-12-21", ...weeks, ...(saved.includes("add") ? [[]] : []))(), "/api/program/weeks": () => {
    saved.push("add");
    return Response.json({ id: "w4" });
  } });
  await heading("Your program: week 1");
  const usual = vi.mocked(fetch).getMockImplementation();
  vi.mocked(fetch).mockImplementation((address, request) => address === "/api/program/weeks/w1/2"
    ? new Promise((done) => { finishChoice = () => { saved.push("choice"); done(new Response(null, { status: 204 })); }; })
    : usual?.(address, request) ?? Promise.reject(new Error()));

  type("Tuesday", "2");
  press("Add a week");
  await waitFor(() => { expect(vi.mocked(fetch).mock.calls.at(-1)?.[0]).toBe("/api/program/weeks/w1/2"); });
  expect(saved).toEqual([]);
  finishChoice();

  await heading("Your program: week 4");
  expect(saved).toEqual(["choice", "add"]);
  expect(sent("POST")).toEqual(["/api/program/weeks", { today: "2026-12-30" }]);
  expect(document.activeElement?.textContent).toBe("Your program: week 4");
});

test("makes another week the current one, and says so", async () => {
  let start = "2026-12-21";
  open("/program/w3", signedIn, { ...program, "/api/program": () => savedWeeks(start, ...weeks)(), "/api/program/current": () => {
    start = "2026-12-14";
    return Response.json({ id: "w3" });
  } });
  await heading("Your program: week 3");
  press("Make this the current week");

  await waitFor(() => { expect(document.activeElement?.textContent).toBe("Week 3 of 3, the current week"); });
  expect(sent("PUT")).toEqual(["/api/program/current", { weekId: "w3", today: "2026-12-30" }]);
  expect(screen.queryByRole("button", { name: "Make this the current week" })).toBeNull();
});

test("says so when a week can't be added", async () => {
  open("/program", signedIn, { ...program, "/api/program/weeks": () => new Response(null, { status: 500 }) });
  await heading("Your program: week 2");
  press("Add a week");

  expect((await screen.findByRole("alert")).textContent).toBe("The week wasn't saved. Try again in a moment.");
  expect(document.activeElement).toBe(screen.getByRole("alert"));
  expect(document.title).toContain("Error: ");
});

test("opens the new week when another tab changed the weeks in the meantime", async () => {
  let ids = ["a"];
  open("/program", signedIn, {
    "/api/program": () => Response.json({ usesKilograms: false, start: "2026-12-28", weeks: ids.map((id) => ({ id, days: [] })) }),
    "/api/program/weeks": () => {
      ids = ["a", "other", "new"];
      return Response.json({ id: "new" });
    },
  });
  await heading("Your program");
  press("Add a week");

  await heading("Your program: week 3");
});

test("deletes the week that was on the page, also when another tab changed the weeks in the meantime", async () => {
  let ids = ["a", "b", "c", "d"];
  open("/program/c", signedIn, { "/api/program": () => Response.json({ usesKilograms: false, start: "2026-12-28", weeks: ids.map((id) => ({ id, days: [] })) }), "/api/program/weeks/c?today=2026-12-30": () => new Response(null, { status: 204 }) });
  await heading("Your program: week 3");
  ids = ["b", "c", "d"];
  fireEvent.click(screen.getByRole("link", { name: "Delete week 3" }));

  await heading("Delete week 2?"); // The same week, which is now in another place.
  press("Delete week");
  await heading("Your program: week 1");
  expect(vi.mocked(fetch).mock.calls).toContainEqual(["/api/program/weeks/c?today=2026-12-30", { method: "DELETE" }]);
});

test("doesn't open the numbers of another week when the one on the page is gone", async () => {
  let weeksNow = weeks;
  open("/program/0", signedIn, { ...program, "/api/program": () => Response.json({ usesKilograms: false, start: "2026-12-21", weeks: weeksNow.map((days) => ({ id: String(weeks.indexOf(days)), days: days.map(({ dayId }) => ({ weekday: 1, dayId, numbers: [] })) })) }) });
  await heading("Your program: week 1");
  weeksNow = weeks.slice(1);
  fireEvent.click(screen.getByRole("link", { name: "Set the numbers for Monday" }));

  await heading("Page not found");
});

test("says why a week can't be deleted or added", async () => {
  const refuse = (reason: string) => () => Response.json({ errors: { weeks: [reason] } }, { status: 400 });
  open("/program/w3", signedIn, { ...program, "/api/program/weeks": refuse("No more weeks."), "/api/program/weeks/w3?today=2026-12-30": refuse("Not the last one.") });
  await heading("Your program: week 3");
  press("Add a week");
  expect((await screen.findByRole("alert")).textContent).toBe("The week wasn't saved. No more weeks.");

  fireEvent.click(screen.getByRole("link", { name: "Delete week 3" }));
  await heading("Delete week 3?");
  press("Delete week");
  expect((await screen.findByRole("alert")).textContent).toBe("The week wasn't deleted. Not the last one.");
});

test("keeps the week that was left open when the next one starts, and marks the new current week", async () => {
  open("/program", signedIn, program);
  await screen.findByRole("heading", { name: "Week 2 of 3, the current week" });

  vi.setSystemTime(new Date(2027, 0, 4, 8));
  act(() => { document.dispatchEvent(new Event("visibilitychange")); });
  expect(await screen.findByRole("link", { name: "Week 3 (now)" })).toBeTruthy();
  expect(screen.getByRole("heading", { level: 1 }).textContent).toBe("Your program: week 2");
  expect(screen.getByRole("button", { name: "Make this the current week" })).toBeTruthy();
});

test("offers no more weeks than the server allows", async () => {
  open("/program", signedIn, { "/api/program": savedWeeks("2026-12-28", ...Array.from({ length: 52 }, () => [])) });
  await heading("Your program: week 1");

  expect(screen.queryByRole("button", { name: "Add a week" })).toBeNull();
});

test("deletes a week", async () => {
  open("/program/w3", signedIn, { ...program, "/api/program/weeks/w3?today=2026-12-30": () => new Response(null, { status: 204 }) });
  await heading("Your program: week 3");
  fireEvent.click(screen.getByRole("link", { name: "Delete week 3" }));
  await heading("Delete week 3?");
  expect(screen.getByRole("link", { name: "Cancel" }).getAttribute("href")).toBe("/program/w3");
  press("Delete week");

  await heading("Your program: week 2");
  expect(vi.mocked(fetch).mock.calls).toContainEqual(["/api/program/weeks/w3?today=2026-12-30", { method: "DELETE" }]);
});

test("has no page to delete the only week", async () => {
  open("/program/w1/delete", signedIn);
  await heading("Page not found");
});

test("has no page to delete a week that doesn't exist", async () => {
  open("/program/w4/delete", signedIn, program);
  await heading("Page not found");
});

test.each(["/program", "/program/w4", "/program/monday"])("opens the current week at %s, and takes its place for Back", async (address) => {
  const router = open(address, signedIn, program);
  await heading("Your program: week 2");

  expect([router.state.location.pathname, router.state.historyAction]).toEqual(["/program/w2", "REPLACE"]);
});

test("goes back from the program to the start page", async () => {
  const router = open("/", signedIn, program);
  fireEvent.click(await screen.findByRole("link", { name: "Change your program" }));
  await heading("Your program: week 2");

  await act(() => router.navigate(-1));
  await heading("Your workouts");
});

test("saves the numbers of a day in the week that was open, and goes back to it", async () => {
  open("/program/w3", signedIn, { ...program, "/api/program/weeks/w3/3/numbers": () => Response.json({ id: "2" }) });
  fireEvent.click(await screen.findByRole("link", { name: "Set the numbers for Wednesday" }));
  await heading("Wednesday of week 3: Leg day");
  type("Sets", "4");
  press("Save numbers");

  await heading("Your program: week 3");
  expect(sent("PUT")).toMatchObject(["/api/program/weeks/w3/3/numbers", { movements: [{ sets: 4 }] }]);
});

test("goes back to the same week after changing the day templates", async () => {
  open("/program/w3", signedIn, program);
  for (const [link, page] of [["Create a day template", "Create a day template"], ["Edit Push A", "Edit Push A"], ["Delete Push A", "Delete Push A?"]] as const) {
    fireEvent.click(await screen.findByRole("link", { name: link }));
    await heading(page);
    fireEvent.click(screen.getByRole("link", { name: "Cancel" }));
    await heading("Your program: week 3");
  }
});

test("names the weeks before deleting a day template that is in them", async () => {
  open("/days/1/delete", signedIn, program);
  await heading("Delete Push A?");

  expect(screen.getByText("It is in your program on Monday of week 1 and Wednesday of week 2. Those become rest days.")).toBeTruthy();
});

test("fills in the workout of the week that a date is in", async () => {
  open("/workouts/new", signedIn, program);
  await heading("Log a finished workout");
  expect(screen.getByRole("heading", { level: 2 }).textContent).toBe("Push A"); // Today, in week 2.

  type("Date", "2026-12-21");
  expect(screen.getByRole("heading", { level: 2 }).textContent).toBe("Push A"); // Monday of week 1.
  type("Date", "2026-12-23");
  expect(screen.getByText("Your program has no workout on that day.")).toBeTruthy();
  type("Date", "2026-12-16"); // The week before the first one is the last one.
  expect(screen.getByRole("heading", { level: 2 }).textContent).toBe("Leg day");
});
