import { act, cleanup, fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { added, field, heading, myProgram, open, press, push, sent, signedIn, simulatePopups } from "./testApp";
import type { WorkoutSummary } from "./workouts";

const exact = [{ sets: 3, targets: [{ reps: 8, repsTo: null, seconds: null, weight: 135, inKilograms: false }] }];
const benchDay = { ...push, movements: ["Bench Press"] };

interface Saved { since?: string; skippedUntil?: string; workouts?: WorkoutSummary[] }

const logged = (date: string, isFinished = true): WorkoutSummary => ({ id: date, date, title: "Push A", isFinished });

/** A server that remembers what is logged and skipped. Its program has a workout on Mondays and Fridays. */
function serve({ since, skippedUntil, workouts = [] }: Saved, answers: Record<string, (request?: RequestInit) => Response> = {}) {
  const state = { skippedUntil: skippedUntil ?? null, workouts };
  return {
    "/api/days": () => Response.json([benchDay]),
    "/api/program": () => Response.json({ ...myProgram, since: since ?? null, skippedUntil: state.skippedUntil, weeks: [{ id: "w1", days: [1, 5].map((weekday) => ({ weekday, dayId: "1", numbers: exact })) }] }),
    "/api/workouts": (request?: RequestInit) => {
      if (!request) {
        return Response.json(state.workouts);
      }

      const { id, workout } = JSON.parse(request.body as string) as { id: string; workout: WorkoutSummary };
      state.workouts = [...state.workouts, { ...workout, id }].sort((one, other) => other.date.localeCompare(one.date));
      return Response.json({ id, updatedAtUtc: "later" });
    },
    "/api/program/skipped": (request?: RequestInit) => {
      state.skippedUntil = (JSON.parse(request?.body as string) as { until: string }).until;
      return new Response(null, { status: 204 });
    },
    ...answers,
  };
}

const card = () => screen.queryByRole("region", { name: /without a log$/ });
const focused = () => document.activeElement?.textContent;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) }); // A Wednesday. The Mondays and Fridays before it are the 28th, 25th, 21st and 18th.
  simulatePopups();
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test.each<[string, Saved, string | null]>([
  ["each planned day of two weeks", { since: "2026-01-01" }, "4 sessions without a log"],
  ["none for someone who just made their first program", {}, null],
  ["the days since the first workout", { workouts: [logged("2026-12-25"), logged("2026-12-20")] }, "2 sessions without a log"],
  ["the days since switching", { since: "2026-12-25", workouts: [logged("2026-12-01")] }, "2 sessions without a log"],
  ["no days with a workout, also when it isn't finished", { since: "2026-01-01", workouts: [logged("2026-12-28", false), logged("2026-12-25")] }, "2 sessions without a log"],
  ["no days that were skipped", { since: "2026-01-01", skippedUntil: "2026-12-25" }, "1 session without a log"],
  ["none when the last one was skipped", { since: "2026-01-01", skippedUntil: "2026-12-28" }, null],
])("asks about %s", async (_, saved, title) => {
  open("/", signedIn, serve(saved));
  await heading("Your workouts");

  expect(card()?.querySelector("h2")?.textContent ?? null).toBe(title);
});

test("doesn't ask about today, and still asks about a day exactly two weeks ago", async () => {
  vi.setSystemTime(new Date(2027, 0, 1, 12)); // A Friday, with the 18th two weeks ago.
  open("/missed", signedIn, serve({ since: "2026-01-01" }));

  await heading("Missed session: Friday, December 18, 2026");
  expect(screen.getByText("3 more after this one.")).toBeTruthy();
});

test("goes through the days, from the oldest one, and back to the start page", async () => {
  const router = open("/", signedIn, serve({ since: "2026-12-21" }));
  fireEvent.click(await screen.findByRole("link", { name: "Fill them in" }));

  await heading("Missed session: Monday, December 21, 2026");
  expect(screen.queryByLabelText("Date")).toBeNull();
  expect(screen.getByText("2 more after this one.")).toBeTruthy();
  expect(screen.getByText("3 sets of 8 at 135 lb")).toBeTruthy(); // As planned, so there is nothing to fill in.
  press("Save workout");

  await heading("Missed session: Friday, December 25, 2026");
  expect(focused()).toBe("Missed session: Friday, December 25, 2026");
  press("Skip");

  await heading("Missed session: Monday, December 28, 2026");
  expect(focused()).toBe("Missed session: Monday, December 28, 2026");
  expect(sent("PUT")).toEqual(["/api/program/skipped", { until: "2026-12-25" }]);
  expect(screen.getByText("This is the last one.")).toBeTruthy();
  expect(screen.queryByRole("button", { name: "Skip all" })).toBeNull();
  press("Change Bench Press");
  fireEvent.change(field("Set 1: reps"), { target: { value: "6" } });
  press("Save workout");

  await heading("Your workouts");
  expect(router.state.location.pathname).toBe("/");
  expect(card()).toBeNull();
  expect(added()).toMatchObject([
    { workout: { date: "2026-12-21", title: "Push A", isFinished: true } },
    { workout: { date: "2026-12-28", isFinished: true, movements: [{ sets: [{ reps: 6 }, { reps: 8 }, { reps: 8 }] }] } },
  ]);
  expect(new Set(added().map(({ id }) => id)).size).toBe(2);
});

test("keeps asking about the rest when someone leaves halfway", async () => {
  open("/missed", signedIn, serve({ since: "2026-12-21" }));
  await heading("Missed session: Monday, December 21, 2026");
  press("Skip");
  await heading("Missed session: Friday, December 25, 2026");
  fireEvent.click(screen.getByRole("link", { name: "Finish later" }));

  await heading("Your workouts");
  expect(card()?.querySelector("h2")?.textContent).toBe("2 sessions without a log");
});

test.each([["/", "the start page"], ["/missed", "the page for one day"]])("skips all of them at once at %s, %s", async (address) => {
  open(address, signedIn, serve({ since: "2026-12-21" }));
  fireEvent.click(await screen.findByRole("button", { name: "Skip all" }));

  await waitFor(() => { expect(screen.queryByRole("button", { name: /^Skip/ })).toBeNull(); });
  await heading("Your workouts");
  expect(card()).toBeNull();
  expect(focused()).toBe("Your workouts");
  expect(sent("PUT")).toEqual(["/api/program/skipped", { until: "2026-12-28" }]);
});

test.each([["/", 500, "Try again in a moment."], ["/missed", 401, "signed out"]])("says at %s that skipping failed", async (address, status, words) => {
  open(address, signedIn, serve({ since: "2026-12-21" }, { "/api/program/skipped": () => new Response(null, { status }) }));
  fireEvent.click(await screen.findByRole("button", { name: "Skip all" }));

  const alert = await screen.findByRole("alert");
  expect(alert.textContent).toContain(words);
  expect(document.activeElement).toBe(alert);
  expect(document.title).toMatch(/^Error: /);
  expect(screen.getByRole<HTMLButtonElement>("button", { name: "Skip all" }).disabled).toBe(false);
});

test("takes the error out of the title of the start page when skipping works after all", async () => {
  const server = serve({ since: "2026-12-21" });
  let tries = 0;
  open("/", signedIn, { ...server, "/api/program/skipped": (request) => ++tries === 1 ? new Response(null, { status: 500 }) : server["/api/program/skipped"](request) });
  fireEvent.click(await screen.findByRole("button", { name: "Skip all" }));
  await screen.findByRole("alert");
  press("Skip all");

  await waitFor(() => { expect(card()).toBeNull(); });
  expect(document.title).toBe("Your workouts - LifeSync Workouts");
});

test("says at both places what failed", async () => {
  const failed = () => new Response(null, { status: 500 });
  open("/missed", signedIn, serve({ since: "2026-12-28" }, { "/api/program/skipped": failed }));
  await heading("Missed session: Monday, December 28, 2026");
  press("Skip");
  await screen.findByText("Nothing was skipped. Try again in a moment.");
  expect(document.title).toMatch(/^Error: /);
  vi.mocked(fetch).mockImplementation(() => Promise.resolve(failed()));
  press("Save workout");

  await screen.findByText("The workout wasn't saved. Try again in a moment.");
  expect(document.activeElement?.textContent).toBe("The workout wasn't saved. Try again in a moment.");
});

test("can't save and skip at the same time", async () => {
  open("/missed", signedIn, serve({ since: "2026-12-21" }));
  await heading("Missed session: Monday, December 21, 2026");
  const isDisabled = (name: string) => screen.getByRole<HTMLButtonElement>("button", { name }).disabled;
  vi.mocked(fetch).mockImplementation(() => new Promise(() => { /* Never answers. */ }));
  press("Save workout");
  await screen.findByRole("button", { name: "Saving…" });
  expect([isDisabled("Skip"), isDisabled("Skip all")]).toEqual([true, true]);
  cleanup();

  open("/missed", signedIn, serve({ since: "2026-12-21" }));
  await heading("Missed session: Monday, December 21, 2026");
  vi.mocked(fetch).mockRejectedValue(new Error("No connection"));
  press("Skip");
  expect([isDisabled("Save workout"), isDisabled("Skip all")]).toEqual([true, true]);
  await screen.findByText(/the server can't be reached/);
  expect(isDisabled("Save workout")).toBe(false);
});

test("keeps the oldest day, and what was typed for it, after midnight", async () => {
  vi.setSystemTime(new Date(2027, 0, 1, 12));
  open("/missed", signedIn, serve({ since: "2026-01-01" }));
  await heading("Missed session: Friday, December 18, 2026");
  press("Change Bench Press");
  fireEvent.change(field("Set 1: reps"), { target: { value: "6" } });
  vi.setSystemTime(new Date(2027, 0, 2, 0, 5));
  act(() => { document.dispatchEvent(new Event("visibilitychange")); });

  expect(field("Set 1: reps").value).toBe("6");
});

test("says so when there is nothing to fill in", async () => {
  open("/missed", signedIn, serve({}));

  await heading("No missed sessions");
  expect(screen.getByRole("link", { name: "Back to today" }).getAttribute("href")).toBe("/");
});

test("only congratulates after the program once the missed sessions are handled", async () => {
  open("/", signedIn, serve({ since: "2026-12-21" }, {
    "/api/program/suggestions?today=2026-12-30": () => Response.json({ isOn: true, isNew: true, roundEnd: "2026-12-28", days: [{ weekId: "w1", weekday: 1, dayId: "1", movements: ["Up"] }] }),
  }));
  await heading("Your workouts");
  expect(screen.queryByRole("dialog")).toBeNull();
  press("Skip all");

  expect(await screen.findByRole("dialog", { name: "Congrats on a great program!" })).toBeTruthy();
});
