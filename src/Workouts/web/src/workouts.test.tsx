import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import type { Numbers, Target } from "./numbers";
import { card, field, heading, open, press, push, savedProgram, sent, signedIn, type } from "./testApp";
import type { WorkoutContent } from "./workouts";

const set = (reps: number, weight: number | null = null): Target => ({ reps, repsTo: null, seconds: null, weight, inKilograms: false });
const bench: Numbers = { sets: 3, targets: [{ ...set(8, 135), repsTo: 12 }] };
const dips: Numbers = { sets: 2, targets: [set(10)] };
const none: Numbers = { sets: null, targets: [] };
const legs = { ...push, id: "2", title: "Leg day", movements: ["Squat"] };
const program = { "/api/days": () => Response.json([push, legs]), "/api/program": savedProgram({ weekday: 1, dayId: "2", numbers: [dips] }, { weekday: 3, dayId: "1", numbers: [bench, dips, none] }) };

const begun: WorkoutContent = { date: "2026-12-30", title: "Push A", isFinished: false, movements: [{ name: "Bench Press", plan: bench, sets: [] }, { name: "Dips", plan: dips, sets: [] }, { name: "Pushups", plan: none, sets: [] }] };
const finished: WorkoutContent = { ...begun, isFinished: true, movements: begun.movements.map((movement, index) => (index === 1 ? { ...movement, sets: [set(10), set(10)] } : movement)) };

/** What the server answers when this workout is in it. */
function stored(workout: WorkoutContent, answer: () => Response = () => Response.json({ id: "9", updatedAtUtc: "later" })) {
  const { date, title, isFinished } = workout;
  return {
    ...program,
    "/api/workouts": (request?: RequestInit) => (request?.method === "POST" ? answer() : Response.json([{ id: "9", date, title, isFinished }])),
    "/api/workouts/9": (request?: RequestInit) => (request ? answer() : Response.json({ id: "9", updatedAtUtc: "first", workout })),
  };
}

/** The last thing that was sent. */
const lastSent = () => JSON.parse(vi.mocked(fetch).mock.calls.findLast(([, request]) => request?.body)?.[1]?.body as string) as { updatedAtUtc: string; workout: WorkoutContent };
/** The workout that was sent to be added. */
const added = () => (sent("POST")?.[1] as { workout: WorkoutContent }).workout;
const group = (name: string) => within(screen.getByRole("group", { name }));

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) }); // A Wednesday.
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("begins today's workout with its plan", async () => {
  open("/", signedIn, { ...stored(begun), "/api/workouts": (request) => Response.json(request ? { id: "9", updatedAtUtc: "first" } : []) });
  await heading("Your workouts");
  press("Start session");

  await heading("Push A");
  expect(sent("POST")?.[0]).toBe("/api/workouts");
  expect(added()).toEqual(begun);
  expect(screen.getByRole("heading", { name: "Bench Press" })).toBeTruthy();
  expect(screen.getByText("Planned: 3 sets of 8-12 at 135 lb")).toBeTruthy();
});

test("says so when a workout can't begin", async () => {
  open("/", signedIn, { ...program, "/api/workouts": (request) => (request ? new Response(null, { status: 500 }) : Response.json([])) });
  await heading("Your workouts");
  press("Start session");

  expect((await screen.findByRole("alert")).textContent).toContain("Try again in a moment.");
  expect(screen.getByRole<HTMLButtonElement>("button", { name: "Start session" }).disabled).toBe(false);
});

test("goes on with an open workout instead of beginning another one", async () => {
  open("/", signedIn, stored(begun));
  await heading("Your workouts");

  expect(screen.queryByRole("button", { name: "Start session" })).toBeNull();
  expect(screen.queryByRole("link", { name: /^Start/ })).toBeNull();
  expect(card().queryByRole("link", { name: "Log session" })).toBeNull();
  expect(screen.getByRole("link", { name: "Continue session: Push A" }).getAttribute("href")).toBe("/workouts/9/log");
});

test("shows that today's workout is done", async () => {
  open("/", signedIn, stored(finished));
  await heading("Your workouts");

  expect(screen.queryByRole("button", { name: "Start session" })).toBeNull();
  expect(card().getByRole("link", { name: "View session: Push A" }).getAttribute("href")).toBe("/workouts/9");
});

test("only offers to begin today's workout when there is one", async () => {
  open("/", signedIn, { ...program, "/api/program": savedProgram({ weekday: 1, dayId: "2" }) });
  await heading("Your workouts");
  expect(screen.queryByRole("button", { name: "Start session" })).toBeNull(); // Today is a rest day.
  expect(card().getByRole("link", { name: "Log session" })).toBeTruthy();
  expect(screen.getByRole("link", { name: "Start session" }).getAttribute("href")).toBe("/workouts/begin");
  expect(screen.queryByRole("link", { name: "Start a different session" })).toBeNull();
});

test("saves each set, and suggests the same for the next one", async () => {
  open("/workouts/9/log", signedIn, stored(begun));
  await heading("Push A");
  expect([field("Reps").value, field("Weight (lb)").value]).toEqual(["8", "135"]);
  type("Reps", "11");
  press("Set 1 done");

  await screen.findByText("Set 1 is saved.");
  expect(lastSent()).toEqual({ updatedAtUtc: "first", workout: { ...begun, movements: [{ name: "Bench Press", plan: bench, sets: [set(11, 135)] }, ...begun.movements.slice(1)] } });
  expect(field("Reps").value).toBe("11");
  type("Weight (lb)", "140");
  press("Set 2 done");

  await screen.findByText("Set 2 is saved.");
  expect(lastSent().updatedAtUtc).toBe("later");
  expect(lastSent().workout.movements[0]?.sets).toEqual([set(11, 135), set(11, 140)]);
  expect(screen.getByText("Done: 11 reps at 135 lb, 11 reps at 140 lb")).toBeTruthy();
  expect(screen.getByRole("button", { name: "Bench Press: 2 of 3 sets" }).getAttribute("aria-current")).toBe("step");
});

test("takes back the last set, so that it can be corrected", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Bench Press", plan: bench, sets: [set(8, 135), set(80, 135)] }] }));
  await heading("Push A");
  press("Undo last set");

  await screen.findByText("Set 2 was removed.");
  expect(lastSent().workout.movements[0]?.sets).toEqual([set(8, 135)]);
  expect(field("Reps").value).toBe("80");
  expect(document.activeElement).toBe(field("Reps"));
  expect(screen.getByRole("button", { name: "Set 2 done" })).toBeTruthy();
});

test("moves between movements, and moves focus along", async () => {
  open("/workouts/9/log", signedIn, stored(begun));
  await heading("Push A");
  press("Next movement");
  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Dips" }));
  expect(field("Reps").value).toBe("10");

  press("Pushups: 0 sets");
  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Pushups" }));
  expect(screen.queryByRole("button", { name: "Next movement" })).toBeNull();
  press("Time instead of reps for Pushups");
  type("Time (seconds or 1:30)", "1:30");
  press("Set 1 done");

  await screen.findByText("Set 1 is saved.");
  expect(lastSent().workout.movements[2]?.sets).toEqual([{ reps: null, repsTo: null, seconds: 90, weight: null, inKilograms: false }]);
  expect(field("Time (seconds or 1:30)").value).toBe("1:30");
  expect(screen.queryByRole("button", { name: /instead of/ })).toBeNull(); // One movement is counted in one way.
});

test.each<[string, Target[][], string]>([
  ["the movement that isn't done yet", [[set(8)], [], []], "Bench Press"],
  ["the one after it", [[set(8), set(8), set(8)], [], []], "Dips"],
  ["the one after the last one done, when one was skipped", [[], [set(10), set(10)], []], "Pushups"],
  ["the last one", [[], [], [set(8)]], "Pushups"],
])("goes on at %s", async (_, sets, name) => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: begun.movements.map((movement, index) => ({ ...movement, sets: sets[index] ?? [] })) }));
  await heading("Push A");

  expect(screen.getAllByRole("heading", { level: 2 })[0]?.textContent).toBe(name);
});

const planDone = "You've done every set you planned.";
const buttons = (name: string) => screen.queryAllByRole("button", { name });

/** Checks that the fields are closed, and that focus is on what the page says instead. */
function expectClosed() {
  expect(screen.queryByLabelText("Reps")).toBeNull();
  expect(document.activeElement).toBe(screen.getByText(planDone));
}

test("says what to do in each set, with its own numbers", async () => {
  const each = { sets: 2, targets: [set(8, 135), set(6, 145)] };
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Bench Press", plan: each, sets: [] }] }));
  await heading("Push A");
  expect(screen.getByRole("group", { name: "Set 1 of 2: aim for 8 reps at 135 lb" })).toBeTruthy();
  press("Set 1 done");

  await screen.findByText("Set 1 is saved.");
  const goal = screen.getByText("Set 2 of 2: aim for 6 reps at 145 lb");
  expect(goal.getAttribute("role")).toBe("status"); // So that screen readers say it when it changes.
  expect([field("Reps").value, field("Weight (lb)").value]).toEqual(["6", "145"]);
});

test("closes the fields after the last planned set, and opens them for each extra one", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Dips", plan: dips, sets: [set(10)] }, ...begun.movements.slice(2)] }));
  await heading("Push A");
  type("Reps", "9");
  press("Set 2 done");
  await screen.findByText("Set 2 is saved.");
  expectClosed();
  expect([buttons("Next movement"), buttons("Finish workout")].map(({ length }) => length)).toEqual([1, 1]);

  for (const number of ["3", "4"]) {
    press("Add another set");
    expect(screen.getByRole("group", { name: `Extra set, set ${number}` })).toBeTruthy();
    expect(screen.queryByText(planDone)).toBeNull();
    expect(document.activeElement).toBe(field("Reps"));
    expect(field("Reps").value).toBe("9");
    press(`Set ${number} done`);
    await screen.findByText(`Set ${number} is saved.`);
    expectClosed();
  }

  expect(lastSent().workout.movements[0]).toEqual({ name: "Dips", plan: dips, sets: [set(10), set(9), set(9), set(9)] });
  press("Next movement");
  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Pushups" }));
});

test("only moves on when the last movement is done too", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Bench Press", plan: dips, sets: [set(8), set(8)] }, { name: "Dips", plan: dips, sets: [set(10), set(10)] }] }));
  await heading("Push A");
  press("Bench Press: 2 of 2 sets");
  press("Next movement"); // "Finish workout" takes its place, and must not be pressed by the same click.

  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Dips" }));
  expect(buttons("Finish workout")).toHaveLength(1);
  expect(sent("PUT")).toBeUndefined();
});

test("offers to finish once every set of the last movement is done", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Dips", plan: dips, sets: [set(10), set(10), set(8)] }] })); // Already past its plan.
  await heading("Push A");
  expect(screen.getByText(planDone)).toBeTruthy();
  expect(screen.queryByLabelText("Reps")).toBeNull();
  expect(buttons("Next movement")).toHaveLength(0);
  expect(buttons("Finish workout")).toHaveLength(1);

  press("Add another set");
  expect(buttons("Finish workout")).toHaveLength(1);
  type("Reps", "7");
  press("Finish workout"); // Also saves the extra set that was only typed.
  await waitFor(() => { expect(sent("PUT")).toBeDefined(); });
  expect(lastSent().workout).toMatchObject({ isFinished: true, movements: [{ sets: [set(10), set(10), set(8), set(7)] }] });
});

test("doesn't log an extra set that nobody typed", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Dips", plan: dips, sets: [set(10), set(10)] }] }));
  await heading("Push A");
  press("Add another set");
  press("Finish workout");

  await waitFor(() => { expect(sent("PUT")).toBeDefined(); });
  expect(lastSent().workout.movements[0]?.sets).toEqual([set(10), set(10)]);
});

test.each<[string, Target[], string]>([
  ["planned", [set(10), set(80)], "Set 2 of 2: aim for 10 reps"],
  ["extra", [set(10), set(10), set(80)], "Extra set, set 3"],
])("opens the fields again to correct the last %s set", async (_, sets, goal) => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Dips", plan: dips, sets }] }));
  await heading("Push A");
  press("Undo last set");

  expect(await screen.findByRole("group", { name: goal })).toBeTruthy();
  expect(field("Reps").value).toBe("80");
  expect(document.activeElement).toBe(field("Reps"));
  type("Reps", "8");
  press(`Set ${String(sets.length)} done`);
  await screen.findByText(`Set ${String(sets.length)} is saved.`);
  expect(lastSent().workout.movements[0]?.sets).toEqual([...sets.slice(0, -1), set(8)]);
  expectClosed();
});

test("keeps the fields open without a planned number of sets, and leads to the program", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Pushups", plan: none, sets: [set(15)] }] }));
  await heading("Push A");
  expect(screen.getByRole("link", { name: "Add them to your program for next time" }).getAttribute("href")).toBe("/program");
  type("Reps", "16");
  expect(screen.queryByRole("link", { name: /^Add them/ })).toBeNull(); // Leaving now would lose the set.
  type("Reps", "15");
  press("Set 2 done");

  await screen.findByText("Set 2 is saved.");
  expect(screen.getByRole("group", { name: "No sets or reps planned" })).toBeTruthy();
  expect(field("Reps").value).toBe("15");
});

test.each<[string, Numbers, string]>([
  ["with", dips, planDone],
  ["without", none, "You've logged 50 sets, the most for one movement."],
])("stops at the most sets %s a plan", async (_, plan, text) => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Dips", plan, sets: Array.from({ length: 49 }, () => set(10)) }] }));
  await heading("Push A");
  if (plan === dips) {
    press("Add another set");
  }

  press("Set 50 done");
  await screen.findByText("Set 50 is saved.");
  expect(document.activeElement).toBe(screen.getByText(text));
  expect(buttons("Add another set")).toHaveLength(0);
  expect(buttons("Finish workout")).toHaveLength(1);
});

test("asks for the reps before a set is saved", async () => {
  open("/workouts/9/log", signedIn, stored(begun));
  await heading("Push A");
  type("Reps", "");
  press("Set 1 done");

  expect(document.activeElement).toBe(field("Reps"));
  expect(screen.getByText("Enter how many reps you did.")).toBeTruthy();
  expect(sent("PUT")).toBeUndefined();
});

test("keeps a set that couldn't be saved, to try again", async () => {
  let reachable = false;
  open("/workouts/9/log", signedIn, stored(begun, () => {
    if (!reachable) {
      throw new TypeError("Failed to fetch");
    }

    return Response.json({ id: "9", updatedAtUtc: "later" });
  }));
  await heading("Push A");
  type("Reps", "9");
  press("Set 1 done");
  expect((await screen.findByRole("alert")).textContent).toContain("can't be reached");
  expect(field("Reps").value).toBe("9");

  reachable = true;
  press("Set 1 done");
  await screen.findByText("Set 1 is saved.");
  expect(lastSent().workout.movements[0]?.sets).toEqual([set(9, 135)]);
  expect(screen.queryByRole("alert")).toBeNull();
});

test("saves a set once when the button is pressed twice", async () => {
  open("/workouts/9/log", signedIn, stored(begun));
  await heading("Push A");
  press("Set 1 done");
  press("Saving…");

  await screen.findByText("Set 1 is saved.");
  expect(vi.mocked(fetch).mock.calls.filter(([, request]) => request?.method === "PUT")).toHaveLength(1);
});

test("finishes a workout, and shows what was done", async () => {
  let current = { ...finished, isFinished: false };
  open("/workouts/9/log", signedIn, { ...stored(current), "/api/workouts/9": (request) => {
    if (request) {
      current = (JSON.parse(request.body as string) as { workout: WorkoutContent }).workout;
    }

    return Response.json({ id: "9", updatedAtUtc: "later", workout: current });
  } });
  await heading("Push A");
  press("Finish workout");

  expect(await screen.findByText("Wednesday, December 30, 2026")).toBeTruthy();
  expect(sent("PUT")?.[1]).toEqual({ updatedAtUtc: "later", workout: finished });
  expect(within(screen.getByRole("main")).getAllByRole("listitem").map(({ textContent }) => textContent)).toEqual(["Bench Press: Not done", "Dips: 2 sets of 10", "Pushups: Not done"]);
});

test("saves a typed set when the workout is finished without pressing its button", async () => {
  open("/workouts/9/log", signedIn, stored(begun));
  await heading("Push A");
  type("Reps", "9");
  press("Finish workout");

  await waitFor(() => { expect(sent("PUT")).toBeDefined(); });
  expect(sent("PUT")?.[1]).toMatchObject({ workout: { isFinished: true, movements: [{ sets: [set(9, 135)] }, { sets: [] }, { sets: [] }] } });
});

test.each(["Next movement", "Dips: 0 of 2 sets"])("saves a typed set before going on with '%s'", async (button) => {
  open("/workouts/9/log", signedIn, stored(begun));
  await heading("Push A");
  type("Weight (lb)", "140");
  press(button);

  await screen.findByText("Set 1 of Bench Press is saved.");
  expect(lastSent().workout).toMatchObject({ isFinished: false, movements: [{ sets: [set(8, 140)] }, { sets: [] }, { sets: [] }] });
  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Dips" }));
  expect(field("Reps").value).toBe("10");
});

test("doesn't log numbers that nobody typed", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Bench Press", plan: bench, sets: [set(8, 135), set(80, 135)] }, ...begun.movements.slice(1)] }));
  await heading("Push A");
  press("Undo last set");
  await screen.findByText("Set 2 was removed.");
  press("Next movement"); // The set that was taken back isn't logged again.
  expect(screen.getByRole("button", { name: "Bench Press: 1 of 3 sets" })).toBeTruthy();
  type("Reps", ""); // Emptied, so there is nothing to log.
  press("Finish workout");

  await waitFor(() => { expect(lastSent().workout.isFinished).toBe(true); });
  expect(lastSent().workout.movements.map(({ sets }) => sets)).toEqual([[set(8, 135)], [], []]);
});

test.each(["Finish workout", "Next movement"])("stays at a typed set that can't be read on '%s'", async (button) => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: begun.movements.slice(1) }));
  await heading("Push A");
  type("Reps", "");
  type("Weight (lb)", "25");
  press(button);

  expect(document.activeElement).toBe(field("Reps"));
  expect(screen.getByText("Enter how many reps you did.")).toBeTruthy();
  expect(sent("PUT")).toBeUndefined();
});

test("stays at a typed set that couldn't be saved", async () => {
  open("/workouts/9/log", signedIn, stored(begun, () => new Response(null, { status: 500 })));
  await heading("Push A");
  type("Reps", "9");
  press("Next movement");

  expect((await screen.findByRole("alert")).textContent).toContain("wasn't saved");
  expect(screen.getAllByRole("heading", { level: 2 })[0]?.textContent).toBe("Bench Press");
  expect(field("Reps").value).toBe("9");
});

test("begins another day template with its numbers from the program", async () => {
  open("/workouts/begin", signedIn, { ...stored(begun), "/api/workouts": (request) => Response.json(request ? { id: "9", updatedAtUtc: "first" } : []) });
  await heading("Begin a workout");
  press("Begin Leg day");

  await heading("Push A");
  expect(added()).toEqual({ date: "2026-12-30", title: "Leg day", isFinished: false, movements: [{ name: "Squat", plan: dips, sets: [] }] });
});

test("begins an empty workout, and asks for its first movement", async () => {
  const empty = { ...begun, title: "Workout", movements: [] };
  open("/workouts/begin", signedIn, { ...stored(empty), "/api/workouts": (request) => Response.json(request ? { id: "9", updatedAtUtc: "first" } : []) });
  await heading("Begin a workout");
  press("Begin an empty workout");
  await heading("Workout");
  expect(added()).toEqual(empty);
  expect(screen.queryByRole("button", { name: "Cancel" })).toBeNull();

  press("Add movement");
  expect(document.activeElement).toBe(field("Movement to add"));
  expect(screen.getByText("Enter a movement.")).toBeTruthy();
  type("Movement to add", " Rowing ");
  press("Add movement");
  await screen.findByText("Rowing is added.");
  expect(lastSent().workout.movements).toEqual([{ name: "Rowing", plan: none, sets: [] }]);
  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Rowing" }));
});

test("leads to the open workout instead of beginning another one", async () => {
  open("/workouts/begin", signedIn, stored(begun));
  await heading("Begin a workout");

  expect(screen.getByRole("link", { name: "Continue Push A" }).getAttribute("href")).toBe("/workouts/9/log");
  expect(screen.queryByRole("button", { name: /^Begin/ })).toBeNull();
});

test("swaps a movement that has no sets yet, and keeps its planned reps", async () => {
  open("/workouts/9/log", signedIn, stored(begun));
  await heading("Push A");
  press("Swap movement");
  expect(document.activeElement).toBe(field("Movement instead of Bench Press"));
  press("Cancel");
  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Bench Press" }));
  press("Swap movement");
  type("Movement instead of Bench Press", "Machine Press");
  press("Swap movement");

  await screen.findByText("Bench Press is swapped for Machine Press.");
  expect(lastSent().workout.movements).toEqual([{ name: "Machine Press", plan: { sets: 3, targets: [{ ...set(8), repsTo: 12 }] }, sets: [] }, ...begun.movements.slice(1)]);
  expect([field("Reps").value, field("Weight (lb)").value]).toEqual(["8", ""]);
  expect(screen.getByText("Set 1 of 3: aim for 8-12 reps")).toBeTruthy();
});

test("keeps the sets that were done before a swap, also one that was only typed", async () => {
  open("/workouts/9/log", signedIn, stored(begun));
  await heading("Push A");
  type("Reps", "9");
  press("Swap movement");
  await screen.findByText("Set 1 of Bench Press is saved.");
  expect(screen.getByText("The sets of Bench Press that you did stay.")).toBeTruthy();
  type("Movement instead of Bench Press", "Machine Press");
  press("Swap movement");

  await screen.findByText("Bench Press is swapped for Machine Press.");
  expect(lastSent().workout.movements).toMatchObject([{ name: "Bench Press", sets: [set(9, 135)] }, { name: "Machine Press", plan: { sets: 2 }, sets: [] }, { name: "Dips" }, { name: "Pushups" }]);
});

test("moves on before every planned set is done, and comes back to the rest", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Bench Press", plan: bench, sets: [set(8, 135)] }, ...begun.movements.slice(1)] }));
  await heading("Push A");
  expect(screen.getByText("Next: Dips")).toBeTruthy();
  press("Next movement");
  expect(screen.getByText("Next: Pushups")).toBeTruthy();
  expect(sent("PUT")).toBeUndefined();

  press("Bench Press: 1 of 3 sets");
  expect(screen.getByText("Set 2 of 3: aim for 8-12 reps at 135 lb")).toBeTruthy();
});

test("changes the next movement, and stays at the current one", async () => {
  const movements = [begun.movements[0], { name: "Dips", plan: { sets: 2, targets: [set(10, 25)] }, sets: [] }] as WorkoutContent["movements"];
  open("/workouts/9/log", signedIn, stored({ ...begun, movements }));
  await heading("Push A");
  press("Change next movement");
  expect(document.activeElement).toBe(field("Movement instead of Dips"));
  press("Cancel");
  type("Reps", "9");
  press("Change next movement"); // Also saves the set that was only typed.
  await screen.findByText("Set 1 of Bench Press is saved.");
  type("Movement instead of Dips", "Machine Dips");
  press("Swap movement");

  await screen.findByText("Dips is swapped for Machine Dips.");
  expect(lastSent().workout.movements).toEqual([{ name: "Bench Press", plan: bench, sets: [set(9, 135)] }, { name: "Machine Dips", plan: { sets: 2, targets: [set(10)] }, sets: [] }]);
  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Bench Press" }));
  expect(screen.getByText("Next: Machine Dips")).toBeTruthy();
  press("Next movement");
  expect(screen.queryByText(/^Next:/)).toBeNull(); // The last movement.
  expect(buttons("Change next movement")).toHaveLength(0);
});

test("keeps the sets of the next movement when it is changed", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Bench Press", plan: dips, sets: [set(8), set(8)] }, { name: "Dips", plan: dips, sets: [set(10)] }] }));
  await heading("Push A");
  press("Bench Press: 2 of 2 sets");
  press("Change next movement"); // Also with the fields closed.
  expect(screen.getByText("The sets of Dips that you did stay.")).toBeTruthy();
  type("Movement instead of Dips", "Rowing");
  press("Swap movement");

  await screen.findByText("Dips is swapped for Rowing.");
  expect(lastSent().workout.movements).toMatchObject([{ name: "Bench Press" }, { name: "Rowing", plan: { sets: 1 }, sets: [] }, { name: "Dips", sets: [set(10)] }]);
  expect(screen.getByText("Next: Rowing")).toBeTruthy();
  expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Bench Press" }));
  expect(screen.getByText(planDone)).toBeTruthy();
});

test("keeps the fields as they were while the next movement is changed", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Bench Press", plan: none, sets: [] }, { name: "Dips", plan: dips, sets: [] }] }));
  await heading("Push A");
  press("Time instead of reps for Bench Press");
  press("Change next movement");
  press("Cancel");
  expect(field("Time (seconds or 1:30)")).toBeTruthy();
  press("Change next movement");
  type("Movement instead of Dips", "Rowing");
  press("Swap movement");

  await screen.findByText("Next: Rowing");
  expect(field("Time (seconds or 1:30)")).toBeTruthy();
});

test.each<[string, Target[], string]>([
  ["a set that was taken back", [set(10), set(80)], "Undo last set"],
  ["an extra set", [set(10), set(80)], "Add another set"],
])("keeps %s while the next movement is changed", async (_, sets, button) => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Bench Press", plan: dips, sets }, { name: "Dips", plan: dips, sets: [] }] }));
  await heading("Push A");
  press("Bench Press: 2 of 2 sets");
  press(button);
  await waitFor(() => { expect(field("Reps").value).toBe("80"); });
  await waitFor(() => { expect(screen.queryByRole("button", { name: "Saving…" })).toBeNull(); });
  press("Change next movement");
  type("Movement instead of Dips", "Rowing");
  press("Swap movement");

  await screen.findByText("Next: Rowing");
  expect(field("Reps").value).toBe("80");
});

test("doesn't offer to change a next movement that is done", async () => {
  open("/workouts/9/log", signedIn, stored({ ...begun, movements: [{ name: "Bench Press", plan: bench, sets: [] }, { name: "Dips", plan: dips, sets: [set(10), set(10)] }] }));
  await heading("Push A");
  press("Bench Press: 0 of 3 sets");

  expect(buttons("Next movement")).toHaveLength(1);
  expect(buttons("Change next movement")).toHaveLength(0);
});

test("adds a movement after the current one", async () => {
  open("/workouts/9/log", signedIn, stored(begun));
  await heading("Push A");
  press("Add a movement");
  press("Add movement");
  expect(document.title).toContain("Error: ");
  press("Cancel");
  expect(document.title).not.toContain("Error: ");
  press("Add a movement");
  type("Movement to add", "Rowing");
  press("Add movement");

  await screen.findByText("Rowing is added.");
  expect(lastSent().workout.movements.map(({ name }) => name)).toEqual(["Bench Press", "Rowing", "Dips", "Pushups"]);
  expect(screen.getByText("No sets or reps planned")).toBeTruthy();
});

test("shows what was done last time, and fills in what the plan leaves open", async () => {
  const lastTimes = [{ name: "pushups", date: "2026-12-21", sets: [set(15, 20), set(12, 20)] }, { name: "Dips", date: "2026-12-23", sets: [set(9, 25)] }, { name: "Bench Press", date: "2026-12-23", sets: [set(5, 100)] }];
  open("/workouts/9/log", signedIn, { ...stored(begun), "/api/workouts/last": () => Response.json(lastTimes) });
  await heading("Push A");
  expect(screen.getByText("Last time, Dec 23, 2026: 1 set of 5 at 100 lb")).toBeTruthy();
  const filled = () => [field("Reps").value, field("Weight (lb)").value];
  expect(filled()).toEqual(["8", "135"]);
  press("Next movement");
  expect(filled()).toEqual(["10", "25"]);
  press("Next movement");
  expect(screen.getByText("Last time, Dec 21, 2026: 15 reps at 20 lb, 12 reps at 20 lb")).toBeTruthy();
  expect(filled()).toEqual(["15", "20"]);
  press("Finish workout"); // Nobody typed these numbers, so they aren't logged.

  await waitFor(() => { expect(sent("PUT")).toBeDefined(); });
  expect(lastSent().workout.movements.every(({ sets }) => sets.length === 0)).toBe(true);
});

test("doesn't log more sets for a finished workout", async () => {
  open("/workouts/9/log", signedIn, stored(finished));

  expect(await screen.findByRole("link", { name: "Change workout" })).toBeTruthy();
});

test("logs a workout afterwards, with only what the plan left open to fill in", async () => {
  open("/workouts/new", signedIn, stored(finished));
  await heading("Log a finished workout");
  expect(field("Date").value).toBe("2026-12-30");
  expect(group("Dips").getByText("2 sets of 10")).toBeTruthy();
  expect(group("Dips").queryByRole("textbox")).toBeNull();
  expect(group("Bench Press").getAllByLabelText<HTMLInputElement>(/^Set \d: reps/).map(({ value }) => value)).toEqual(["8", "8", "8"]);

  fireEvent.change(group("Bench Press").getByLabelText("Set 1: reps"), { target: { value: "12" } });
  press("Didn't do it: Pushups");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Change Pushups" }));
  expect(group("Pushups").getByText("Not done")).toBeTruthy();
  press("Save workout");

  await heading("Push A");
  expect(added()).toEqual({ ...begun, isFinished: true, movements: [
    { name: "Bench Press", plan: bench, sets: [set(12, 135), set(8, 135), set(8, 135)] },
    { name: "Dips", plan: dips, sets: [set(10), set(10)] },
    { name: "Pushups", plan: none, sets: [] },
  ] });
});

test("keeps the ID of a workout when it is saved again, so that it isn't added twice", async () => {
  let answers = 0;
  open("/workouts/new", signedIn, stored(finished, () => {
    answers++;
    return answers === 1 ? Response.error() : Response.json({ id: "9", updatedAtUtc: "later" });
  }));
  await heading("Log a finished workout");
  press("Didn't do it: Pushups");
  vi.setSystemTime(new Date(2026, 11, 30, 13)); // Two workouts on one day are in the order in which they were saved.
  press("Save workout");
  await screen.findByRole("alert");
  vi.setSystemTime(new Date(2026, 11, 30, 14));
  fireEvent.change(group("Bench Press").getByLabelText("Set 1: reps"), { target: { value: "12" } });
  press("Save workout");

  await heading("Push A");
  const tries = vi.mocked(fetch).mock.calls.filter(([, request]) => request?.method === "POST")
    .map(([, request]) => JSON.parse(request?.body as string) as { id: string; workout: WorkoutContent });
  expect(tries.map(({ workout }) => workout.movements[0]?.sets[0]?.reps)).toEqual([8, 12]);
  expect(tries[1]?.id).toBe(tries[0]?.id);
  expect(parseInt(tries[0]?.id.slice(0, 13).replace("-", "") ?? "", 16)).toBe(new Date(2026, 11, 30, 13).getTime());
});

test("logs another workout than the program says", async () => {
  open("/workouts/new", signedIn, stored(finished));
  await heading("Log a finished workout");
  press("Choose another workout");
  expect(document.activeElement).toBe(field("Workout"));
  type("Workout", "2");
  expect(screen.getByRole("heading", { level: 2 }).textContent).toBe("Leg day");
  type("Date", "2026-12-29"); // Keeps the choice.
  press("Save workout");

  await heading("Push A");
  expect(added()).toEqual({ date: "2026-12-29", title: "Leg day", isFinished: true, movements: [{ name: "Squat", plan: dips, sets: [set(10), set(10)] }] });
});

test("logs an empty workout afterwards, also without a program", async () => {
  open("/workouts/new", signedIn, { ...stored(finished), "/api/days": () => Response.json([]), "/api/program": savedProgram() });
  await heading("Log a finished workout");
  expect(screen.queryByLabelText("Workout")).toBeNull(); // There is nothing to choose from.
  type("Set 1: reps", "5");
  press("Save workout");
  expect(document.activeElement).toBe(field("Movement"));
  expect(screen.getByText("Enter a movement.")).toBeTruthy();

  type("Movement", " Rowing ");
  press("Add a movement");
  expect(document.activeElement).toBe(screen.getAllByLabelText("Movement")[1]);
  press("Remove the new movement");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Add a movement" }));
  press("Save workout");
  await heading("Push A");
  expect(added()).toEqual({ date: "2026-12-30", title: "Workout", isFinished: true, movements: [{ name: "Rowing", plan: none, sets: [set(5)] }] });
});

test("swaps a movement afterwards, without the weights that were planned for the other one", async () => {
  open("/workouts/new", signedIn, stored(finished));
  await heading("Log a finished workout");
  press("Swap Bench Press");
  expect(document.activeElement).toBe(field("Movement instead of Bench Press"));
  press("Keep Bench Press");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Swap Bench Press" }));
  expect(group("Bench Press").getByLabelText<HTMLInputElement>("Set 1: weight (lb)").value).toBe("135");

  press("Swap Bench Press");
  type("Movement instead of Bench Press", "Machine Press");
  press("Didn't do it: Pushups");
  press("Save workout");
  await heading("Push A");
  expect(added().movements[0]).toEqual({ name: "Machine Press", plan: { sets: 3, targets: [{ ...set(8), repsTo: 12 }] }, sets: [set(8), set(8), set(8)] });
});

test("keeps the weights when the movement of a logged workout is corrected", async () => {
  open("/workouts/9/edit", signedIn, stored({ ...finished, movements: [{ name: "Dips", plan: dips, sets: [set(10, 25)] }] }));
  await heading("Change Push A");
  press("Swap Dips");
  type("Movement instead of Dips", "Pushups");
  press("Save workout");

  await waitFor(() => { expect(sent("PUT")).toBeDefined(); });
  expect(lastSent().workout.movements).toEqual([{ name: "Pushups", plan: dips, sets: [set(10, 25)] }]);
});

test("shows the plan of another date, and keeps what was typed for the first one", async () => {
  open("/workouts/new", signedIn, stored(finished));
  await heading("Log a finished workout");
  fireEvent.change(group("Bench Press").getByLabelText("Set 1: reps"), { target: { value: "12" } });
  type("Date", "2026-12-28");
  expect(screen.getByRole("heading", { level: 2 }).textContent).toBe("Leg day");
  type("Date", "2026-12-29");
  expect(screen.getByText("Your program has no workout on that day.")).toBeTruthy();
  press("Save workout");
  expect(document.activeElement).toBe(field("Workout"));
  expect(document.getElementById("workout-error")?.textContent).toBe("Choose a workout.");

  type("Date", "2026-12-23");
  expect(group("Bench Press").getByLabelText<HTMLInputElement>("Set 1: reps").value).toBe("12");
});

test.each([["2026-12-31", "Choose today or an earlier date."], ["", "Enter the date."], ["1999-12-31", "Choose a date from January 1, 2000 on."]])("refuses the date '%s'", async (date, problem) => {
  open("/workouts/new", signedIn, stored(finished));
  await heading("Log a finished workout");
  type("Date", date);
  press("Save workout");

  expect(document.getElementById("date-error")?.textContent).toBe(problem);
  expect(sent("POST")).toBeUndefined();
});

test.each([
  ["2026-12-28", "2026-12-28"],
  ["2026-12-29", "2026-12-29"], // Also a rest day, when someone asks for it.
  ["2026-12-31", "2026-12-30"],
  ["2026-02-31", "2026-12-30"],
  ["yesterday", "2026-12-30"],
])("starts with the date in the address when it can be logged: %s", async (asked, date) => {
  open(`/workouts/new?date=${asked}`, signedIn, stored(finished));
  await heading("Log a finished workout");

  expect(field("Date").value).toBe(date);
});

test("starts with the last day that had a workout when today is a rest day", async () => {
  vi.setSystemTime(new Date(2027, 0, 3, 8)); // A Sunday.
  open("/workouts/new", signedIn, stored(finished));
  await heading("Log a finished workout");

  expect(field("Date").value).toBe("2026-12-30");
});

test("corrects a finished workout, also its date", async () => {
  open("/workouts/9/edit", signedIn, stored(finished));
  await heading("Change Push A");
  press("Change Dips");
  expect(document.activeElement).toBe(screen.getByLabelText("Set 1: reps"));
  type("Set 2: reps", "7");
  press("Add a set of Dips");
  expect(document.activeElement).toBe(field("Set 3: reps"));
  press("Remove set 1 of Dips");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Add a set of Dips" }));
  type("Date", "2026-12-29"); // A rest day in the program, which doesn't matter here.
  press("Save workout");

  await waitFor(() => { expect(sent("PUT")).toBeDefined(); });
  expect(sent("PUT")?.[1]).toMatchObject({ updatedAtUtc: "first", workout: { date: "2026-12-29", isFinished: true, movements: [{ sets: [] }, { sets: [set(7), set(7)] }, { sets: [] }] } });
});

test("lists past workouts", async () => {
  open("/workouts", signedIn, stored(begun));
  await heading("Past workouts");

  expect(screen.getByRole("link", { name: "Push A" }).getAttribute("href")).toBe("/workouts/9");
  expect(screen.getByText("Wednesday, December 30, 2026, not finished yet")).toBeTruthy();
});

test("deletes a workout", async () => {
  open("/workouts/9/delete", signedIn, stored(finished, () => new Response(null, { status: 204 })));
  await heading("Delete Push A?");
  press("Delete workout");

  await heading("Your workouts");
  expect(vi.mocked(fetch).mock.calls.find(([, request]) => request?.method === "DELETE")?.[0]).toBe("/api/workouts/9");
});

test.each(["/workouts/8", "/workouts/8/log", "/workouts/8/edit", "/workouts/8/delete"])("shows that %s doesn't exist", async (address) => {
  open(address, signedIn, stored(finished));

  await heading("Page not found");
});
