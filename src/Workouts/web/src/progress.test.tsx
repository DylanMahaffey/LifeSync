import { screen, within } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import { heading, open, signedIn } from "./testApp";

afterEach(() => {
  vi.unstubAllGlobals();
});

const time = (workoutId: string, date: string, reps: number, weight: number | null = null) =>
  ({ workoutId, date, set: { reps, repsTo: null, seconds: null, weight, inKilograms: false } });

const newest = time("9", "2026-12-29", 8, 140);
const oldest = time("7", "2026-12-15", 1, 145);
const bench = { id: "m1", name: "Bench Press", usesKilograms: false, best: oldest, times: [newest, time("8", "2026-12-22", 8, 135), oldest] };
const answers = (progress = bench) => ({
  "/api/progress": () => Response.json({ usesKilograms: false, movements: [{ id: "m1", name: "Bench Press", last: newest }, { id: "m2", name: "Dips", last: time("9", "2026-12-29", 12) }] }),
  "/api/progress/m1": () => Response.json(progress),
});

test("lists every movement with its last time", async () => {
  open("/progress", signedIn, answers());
  await heading("Your progress");

  expect(screen.getByRole("link", { name: "Bench Press" }).getAttribute("href")).toBe("/progress/m1");
  expect(screen.getByText("Dec 29, 2026: 8 reps at 140 lb")).toBeTruthy();
  expect(screen.getByText("Dec 29, 2026: 12 reps")).toBeTruthy();
});

test("the list says when there is nothing yet", async () => {
  open("/progress", signedIn, { "/api/progress": () => Response.json({ usesKilograms: false, movements: [] }) });
  await heading("Your progress");

  expect(screen.getByText(/You haven't finished any workouts yet/)).toBeTruthy();
});

test("shows the best set of each time, and links to the workouts", async () => {
  open("/progress/m1", signedIn, answers());
  await heading("Bench Press");

  expect(screen.getByText("Your best set: 1 rep at 145 lb, on Dec 15, 2026")).toBeTruthy();
  const rows = within(document.querySelector<HTMLElement>("ul.weights") as HTMLElement).getAllByRole("listitem");
  expect(rows.map((row) => row.textContent)).toEqual(["Dec 29, 20268 reps at 140 lb", "Dec 22, 20268 reps at 135 lb", "Dec 15, 20261 rep at 145 lb"]);
  expect(screen.getByRole("link", { name: "Dec 22, 2026" }).getAttribute("href")).toBe("/workouts/8");
});

test("weights are in the person's unit", async () => {
  open("/progress/m1", signedIn, answers({ ...bench, usesKilograms: true }));
  await heading("Bench Press");

  expect(screen.getByText("Your best set: 1 rep at 65.8 kg, on Dec 15, 2026")).toBeTruthy();
});

test("a movement that was never done doesn't exist", async () => {
  open("/progress/other", signedIn);
  await heading("Page not found");
});
