import { screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { added, card, field, heading, myProgram, open, press, push, signedIn, type } from "./testApp";

const legs = { ...push, id: "2", title: "Leg day", movements: ["Squat"] };
const run = { ...push, id: "3", title: "Run", movements: ["Treadmill"] };
const eight = { sets: 3, targets: [{ reps: 8, repsTo: null, seconds: null, weight: 135, inKilograms: false }] };
const none = { sets: null, targets: [] };

type Changes = Record<string, string | null>;

/** A server with these changed dates. Its program has Leg day on Mondays, Wednesdays and Fridays. */
function serve(changes: Changes, others: Record<string, (request?: RequestInit) => Response> = {}) {
  return {
    "/api/days": () => Response.json([push, legs, run]),
    "/api/program": () => Response.json({
      ...myProgram, since: "2026-12-21",
      changedDates: Object.entries(changes).map(([date, dayId]) => ({ date, dayId })),
      weeks: [{ id: "w1", days: [1, 3, 5].map((weekday) => ({ weekday, dayId: "2", numbers: [eight] })) }],
    }),
    ...others,
  };
}


beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) }); // A Wednesday.
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("starts the session that today was changed to", async () => {
  open("/", signedIn, serve({ "2026-12-30": "3" }));
  await heading("Your workouts");
  expect(card().getByText("Run")).toBeTruthy();
  expect(screen.getByRole("link", { name: "Start a different session" })).toBeTruthy();
  press("Start session");

  await waitFor(() => { expect(added()).toHaveLength(1); });
  expect(added()[0]?.["workout"]).toMatchObject({ date: "2026-12-30", title: "Run", movements: [{ name: "Treadmill", plan: none }] });
});

test.each([["2027-01-01", 1], ["2026-12-15", 0]])("shows a day that was changed to a workout in a program of only rest days: %s", async (date, carousels) => {
  open("/", signedIn, serve({}, { "/api/program": () => Response.json({ ...myProgram, changedDates: [{ date, dayId: "3" }], weeks: [{ id: "w1", days: [] }] }) }));
  await heading("Your workouts");

  expect(document.querySelectorAll(".carousel")).toHaveLength(carousels);
});

test("offers any session once when today was changed to rest", async () => {
  open("/", signedIn, serve({ "2026-12-30": null }));
  await heading("Your workouts");

  expect(card().getByRole("link", { name: "Start session" }).getAttribute("href")).toBe("/workouts/begin");
  expect(screen.queryByRole("link", { name: "Start a different session" })).toBeNull();
});

test("fills in what a date was changed to when it is logged afterwards", async () => {
  open("/workouts/new", signedIn, serve({ "2026-12-30": null, "2026-12-29": "3" }));
  await heading("Log a finished workout");
  expect(field("Date").value).toBe("2026-12-29"); // Today became a rest day.
  expect(screen.getByRole("heading", { level: 2 }).textContent).toBe("Run");

  type("Date", "2026-12-30");
  expect(screen.getByText("No workout is planned on that day.")).toBeTruthy();
  type("Date", "2026-12-28");
  expect(screen.getByRole("heading", { level: 2 }).textContent).toBe("Leg day");
});

test("only asks about a missed session on a day that still had one", async () => {
  // Without the changes, that would be the 21st, 23rd, 25th and 28th.
  open("/missed", signedIn, serve({ "2026-12-21": null, "2026-12-23": null, "2026-12-25": null, "2026-12-28": null, "2026-12-29": "3" }));

  await heading("Missed session: Tuesday, December 29, 2026");
  expect(screen.getByRole("heading", { level: 2 }).textContent).toBe("Run");
  expect(screen.getByText("This is the last one.")).toBeTruthy();
});
