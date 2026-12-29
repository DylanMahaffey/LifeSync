import { fireEvent, screen, within } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import { heading, open, press, push, savedProgram, sent, signedIn } from "./testApp";

const bench = { sets: 3, targets: [{ reps: 8, repsTo: null, seconds: null, weight: 135, inKilograms: false }] };
const none = { sets: null, targets: [] };
const program = savedProgram({ weekday: 1, dayId: "1", numbers: [bench, none, none] });
const accepted = { "/api/program": program, "/api/program/weeks/w1/1/numbers": () => Response.json({ id: "1" }) };

afterEach(() => {
  vi.unstubAllGlobals();
});

const movement = (name: string) => within(screen.getByRole("group", { name }));
const field = (name: string, label: string) => movement(name).getByLabelText<HTMLInputElement>(label);
const type = (name: string, label: string, value: string) => { fireEvent.change(field(name, label), { target: { value } }); };

test("opens the numbers of a day from the program page", async () => {
  open("/program", signedIn, accepted);
  fireEvent.click(await screen.findByRole("link", { name: "Set the numbers for Monday" }));

  await heading("Monday: Push A");
  expect(screen.getAllByRole("group")).toHaveLength(3);
  expect([field("Bench Press", "Sets").value, field("Bench Press", "Reps from").value, field("Bench Press", "Weight (lb)").value]).toEqual(["3", "8", "135"]);
  expect(field("Dips", "Sets").value).toBe("");
});

test("only links to the numbers of workout days", async () => {
  open("/program", signedIn, accepted);
  await heading("Your program");

  expect(screen.getAllByRole("link", { name: /^Set the numbers/ })).toHaveLength(1);
});

test("saves the numbers for the version of the day template that was opened", async () => {
  open("/program/1/monday", signedIn, accepted);
  await heading("Monday: Push A");
  type("Bench Press", "Weight (lb)", "140");
  type("Bench Press", "Reps to", "12");
  type("Dips", "Sets", "2");
  fireEvent.click(movement("Pushups").getByRole("button", { name: "Time instead of reps for Pushups" }));
  type("Pushups", "Time (seconds or 1:30)", "1:30");
  press("Save numbers");

  await heading("Your program");
  expect(sent("PUT")).toEqual(["/api/program/weeks/w1/1/numbers", {
    dayUpdatedAtUtc: push.updatedAtUtc,
    usesKilograms: false,
    movements: [
      { sets: 3, targets: [{ reps: 8, repsTo: 12, seconds: null, weight: 140, inKilograms: false }] },
      { sets: 2, targets: [] },
      { sets: null, targets: [{ reps: null, repsTo: null, seconds: 90, weight: null, inKilograms: false }] },
    ],
  }]);
});

test("changes the unit of every weight, without changing what is saved for those that weren't typed again", async () => {
  open("/program/1/monday", signedIn, accepted);
  await heading("Monday: Push A");
  press("Use kilograms");
  expect(screen.getByText("Weights are in kilograms.")).toBeTruthy();
  expect(field("Bench Press", "Weight (kg)").value).toBe("61.2");
  type("Dips", "Weight (kg)", "10");
  press("Save numbers");

  await heading("Your program");
  expect(sent("PUT")?.[1]).toMatchObject({ usesKilograms: true, movements: [
    { targets: [{ weight: 135, inKilograms: false }] },
    { targets: [{ weight: 10, inKilograms: true }] },
    none,
  ] });
});

test("gives each set its own numbers, and moves focus to where the person goes on", async () => {
  open("/program/1/monday", signedIn, accepted);
  await heading("Monday: Push A");
  press("Different for each set of Bench Press");
  expect(movement("Bench Press").queryByLabelText("Sets")).toBeNull();
  type("Bench Press", "Set 3: reps from", "6");

  press("Add a set of Bench Press");
  expect(document.activeElement).toBe(field("Bench Press", "Set 4: reps from"));
  press("Remove set 1 of Bench Press");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Add a set of Bench Press" }));
  press("Save numbers");

  await heading("Your program");
  expect(sent("PUT")?.[1]).toMatchObject({ movements: [{ sets: 3, targets: [{ reps: 8 }, { reps: 6 }, { reps: 6 }] }, none, none] });
});

test("moves focus to the first number that can't be read", async () => {
  open("/program/1/monday", signedIn, accepted);
  await heading("Monday: Push A");
  type("Pushups", "Sets", "many");
  type("Dips", "Reps from", "8-10");
  press("Save numbers");

  expect(document.activeElement).toBe(field("Dips", "Reps from"));
  expect(screen.getByText("Enter a whole number from 1 to 1000.")).toBeTruthy();
  expect(document.title).toBe("Error: Monday: Push A - LifeSync Workouts");
  expect(sent("PUT")).toBeUndefined();
});

test("keeps what was typed when the day template was changed somewhere else", async () => {
  open("/program/1/monday", signedIn, { ...accepted, "/api/program/weeks/w1/1/numbers": () => new Response(null, { status: 409 }) });
  await heading("Monday: Push A");
  type("Dips", "Reps from", "12");
  press("Save numbers");

  expect((await screen.findByRole("alert")).textContent).toContain("This workout day was changed somewhere else");
  expect(field("Dips", "Reps from").value).toBe("12");
});

test.each(["/program/1/tuesday", "/program/1/someday", "/program/1/Monday", "/program/2/monday", "/program/monday"])("shows that %s doesn't exist", async (address) => {
  open(address, signedIn, accepted);

  await heading("Page not found");
});
