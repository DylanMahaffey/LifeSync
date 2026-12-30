import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import type { Suggestion } from "./suggestions";
import { field, heading, open, press, savedWeeks, signedIn, type } from "./testApp";

const address = "/api/program/suggestions?today=2026-12-30";
const saved = () => Response.json({ isOn: true });
const seen = () => new Response(null, { status: 204 });

/** A program of two weeks, with these suggestions for the Friday of the second one. */
const suggest = (movements: (Suggestion | null)[], { isNew = true, isOn = true } = {}) => ({
  "/api/program": savedWeeks("2026-12-28", [{ weekday: 1, dayId: "1" }], [{ weekday: 5, dayId: "1" }]),
  "/api/program/suggestions/seen": seen,
  "/api/program/suggestions": saved,
  "/api/program/weeks/w2/5": seen,
  [address]: () => Response.json({ isOn, isNew, roundEnd: "2026-12-28", days: movements.some(Boolean) ? [{ weekId: "w2", weekday: 5, dayId: "1", movements }] : [] }),
});

const requests = (method: string) => vi.mocked(fetch).mock.calls.filter(([, request]) => request?.method === method)
  .map(([url, request]) => [url, JSON.parse(request?.body as string)] as const);

const marks = () => [...document.querySelectorAll(".suggestion")].map((mark) => mark.textContent);

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) }); // A Wednesday.

  // The simulated browser can't open or close a popup yet.
  HTMLDialogElement.prototype.showModal = function showModal() { this.open = true; };
  HTMLDialogElement.prototype.close = function close() { this.open = false; this.dispatchEvent(new Event("close")); };
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test.each<[string, (Suggestion | null)[], string]>([
  ["more", ["Up", null, null], "You finished My program. It looks like it's time for a challenge."],
  ["less", [null, "Down", null], "You finished My program. We have some suggestions to make your next workouts even better."],
  ["both", ["Up", "Down", null], "You finished My program. It looks like it's time for a challenge. We also have some suggestions to make your next workouts even better."],
])("congratulates after the program, and suggests %s", async (_, movements, words) => {
  open("/", signedIn, suggest(movements));

  const popup = await screen.findByRole("dialog", { name: "Congrats on a great program!" });
  expect(document.getElementById(popup.getAttribute("aria-describedby") ?? "")?.textContent.trim()).toBe(words);
});

test("leads to the first week with suggestions, and marks its movements", async () => {
  open("/", signedIn, suggest(["Up", "Down", null]));
  await screen.findByRole("dialog");
  press("See suggestions");

  await heading("My program: week 2");
  expect(requests("PUT")).toEqual([["/api/program/suggestions/seen", { roundEnd: "2026-12-28" }]]);
  expect(marks()).toEqual(["+Bench Press: Ready for more weight or reps", "−Dips: Make it easier, or rest more between sets or days"]);
  expect(screen.getAllByRole("link", { name: /^Week/ }).map(({ textContent }) => textContent)).toEqual(["Week 1 (now)", "Week 2, with suggestions"]);

  fireEvent.click(screen.getByRole("link", { name: "Set the numbers for Friday" }));
  await heading("Friday of week 2: Push A");
  expect(screen.getByRole("group", { name: "Bench Press", description: "Ready for more weight or reps" })).toBeTruthy();
  expect(screen.getByRole("group", { name: "Dips", description: "Make it easier, or rest more between sets or days" })).toBeTruthy();
  expect(marks()).toHaveLength(2);
});

test.each([
  ["a button", () => { press("Not now"); }],
  ["Escape", () => { fireEvent(screen.getByRole("dialog"), new Event("cancel")); }],
  ["Escape, when the browser only says that it is closed", () => { screen.getByRole<HTMLDialogElement>("dialog").close(); }],
])("closes with %s, and remembers that it was seen", async (_, close) => {
  open("/", signedIn, suggest(["Up", null, null]));
  const popup = await screen.findByRole<HTMLDialogElement>("dialog");
  close();

  expect(popup.open).toBe(false);
  expect(document.activeElement).toBe(screen.getByRole("heading", { level: 1 }));
  await waitFor(() => { expect(requests("PUT")).toEqual([["/api/program/suggestions/seen", { roundEnd: "2026-12-28" }]]); });
});

test.each([
  ["were seen before", suggest(["Up", null, null], { isNew: false })],
  ["can't be loaded", { [address]: () => new Response(null, { status: 500 }) }],
])("shows no popup when suggestions %s", async (_, answers) => {
  open("/", signedIn, answers);
  await heading("Your workouts");
  expect(screen.queryByRole("dialog")).toBeNull();
});

test("asks for more time when a movement isn't counted in reps", async () => {
  const numbers = [{ sets: 1, targets: [{ reps: null, repsTo: null, seconds: 60, weight: null, inKilograms: false }] }];
  open("/program/w2", signedIn, { ...suggest(["Up", null, null]), "/api/program": savedWeeks("2026-12-28", [], [{ weekday: 5, dayId: "1", numbers }]) });
  await heading("My program: week 2");
  expect(marks()).toEqual(["+Bench Press: Ready for more weight or time"]);
  fireEvent.click(screen.getByRole("link", { name: "Set the numbers for Friday" }));
  await heading("Friday of week 2: Push A");
  expect(marks()).toEqual(["+Ready for more weight or time"]);
});

test("removes the marks of a day that gets another day template", async () => {
  open("/program/w2", signedIn, suggest(["Up", null, null]));
  await heading("My program: week 2");
  expect(marks()).toHaveLength(1);

  type("Friday", "");
  await screen.findByText("Saved. Friday is now Rest.");
  expect(field("Friday").value).toBe("");
  expect(marks()).toEqual([]);
});

test.each([[true, "off"], [false, "on"]])("suggestions that are on: %s, can be turned %s", async (isOn, change) => {
  let isNowOn = isOn;
  open("/program/w1", signedIn, { ...suggest([null]), "/api/program/suggestions": () => { isNowOn = !isOn; return saved(); }, [address]: () => Response.json({ isOn: isNowOn, isNew: false, days: [] }) });
  await heading("My program: week 1");
  press(`Turn ${change} suggestions`);

  await screen.findByRole("button", { name: `Turn ${isOn ? "on" : "off"} suggestions` });
  expect(requests("PUT")).toEqual([["/api/program/suggestions", { isOn: !isOn }]]);
  expect(await screen.findByText(`Suggestions are now ${change}.`)).toBeTruthy();
  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Week 1 of 2, the current week" }));
});

test("only offers to turn them off in the current program", async () => {
  open("/program/w1", signedIn, { ...suggest(["Up"]), "/api/program/weeks/w1": () => Response.json({ id: "p2", name: "Cut", isCurrent: false, usesKilograms: false, start: "2026-12-28", weeks: [{ id: "w1", days: [] }] }) });
  await heading("Cut");
  expect(within(document.body).queryByRole("button", { name: /suggestions$/ })).toBeNull();
});
