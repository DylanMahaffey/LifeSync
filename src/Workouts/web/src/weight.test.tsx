import { fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { field, heading, open, press, sent, signedIn, type } from "./testApp";
import { checkEntry, checkWeight, compareWeeks, type Weight, type WeightState } from "./weight";

const today = "2026-12-30"; // A Wednesday.
const lb = (date: string, weight: number): Weight => ({ date, weight, inKilograms: false });

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) });
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

/** A server that keeps weights, for someone who agreed to that or not. The start page asks for them from last Monday on. */
function answers(state: Partial<WeightState> = {}) {
  let saved: WeightState = { isTracked: true, inKilograms: false, weights: [], ...state };
  const read = () => Response.json(saved);
  const answer = (request?: RequestInit) => {
    if (request?.method === "PUT") {
      const weight = JSON.parse(request.body as string) as Weight;
      saved = { ...saved, isTracked: true, weights: [weight, ...saved.weights.filter(({ date }) => date !== weight.date)] };
    } else if (request) {
      saved = { ...saved, isTracked: false, weights: [] };
      return new Response(null, { status: 204 });
    }

    return read();
  };
  return { "/api/weights": answer, "/api/weights?from=2026-12-21": read };
}

const summary = () => document.querySelector(".weight p")?.textContent;

test.each([
  ["nothing yet", [], null],
  ["only older weeks", [lb("2026-12-20", 180)], null],
  ["only last week", [lb("2026-12-27", 180), lb("2026-12-21", 181)], "Last week's average was 180.5 lb."],
  ["only this week", [lb("2026-12-30", 180)], "This week's average so far is 180 lb."],
  ["less", [lb("2026-12-30", 179), lb("2026-12-28", 178.5), lb("2026-12-27", 180), lb("2026-12-20", 300)], "This week's average so far is 178.8 lb, 1.2 lb less than last week's 180 lb."],
  ["more", [lb("2026-12-28", 180.3), lb("2026-12-21", 180)], "This week's average so far is 180.3 lb, 0.3 lb more than last week's 180 lb."],
  ["the same", [lb("2026-12-28", 180), lb("2026-12-21", 180)], "This week's average so far is 180 lb, the same as last week's."],
  ["other units", [{ date: "2026-12-28", weight: 80, inKilograms: true }], "This week's average so far is 176.4 lb."],
])("compares this week with last week: %s", (_, weights, expected) => {
  expect(compareWeeks(weights, today, false)).toBe(expected);
});

test("a week goes from Monday to Sunday", () => {
  const weights = [lb("2026-12-28", 180), lb("2026-12-27", 170)];
  expect(compareWeeks(weights, "2026-12-27", false)).toBe("This week's average so far is 170 lb.");
  expect(compareWeeks(weights, "2027-01-03", false)).toBe("This week's average so far is 180 lb, 10 lb more than last week's 170 lb.");
  expect(compareWeeks(weights, "2027-01-04", false)).toBe("Last week's average was 180 lb.");
});

test("has the same limits as the server", () => {
  expect([25, 400].map((weight) => checkWeight(weight, true))).toEqual([null, null]);
  expect([24.99, 400.01].map((weight) => checkWeight(weight, true))).toEqual(Array(2).fill("Enter a weight from 25 to 400 kg, with up to 2 decimals."));
  expect([null, 55.11, 881.85].map((weight) => checkWeight(weight, false))).toEqual(Array(3).fill("Enter a weight from 56 to 881 lb, with up to 2 decimals."));
});

test.each([
  ["1999-12-31", "180", { date: "Choose a date from January 1, 2000 on." }],
  ["0001-01-01", "180", { date: "Choose a date from January 1, 2000 on." }],
  ["2026-12-31", "180", { date: "Choose today or an earlier date." }],
  [today, "180.125", { weight: "Enter a weight from 56 to 881 lb, with up to 2 decimals." }],
])("refuses what the server refuses: %s, %s", (date, weight, errors) => {
  expect(checkEntry({ date, weight, inKilograms: false }, today)).toEqual({ errors });
});

test.each([["2000-01-01", "180.12", 180.12], [today, "180", 180]])("accepts what the server accepts: %s, %s", (date, typed, weight) => {
  expect(checkEntry({ date, weight: typed, inKilograms: false }, today)).toEqual({ content: { date, weight, inKilograms: false, agreedTo: null } });
});

test("asks for today's weight on the start page once", async () => {
  open("/", signedIn, answers({ weights: [lb("2026-12-22", 178)] }));
  await screen.findByRole("region", { name: "Your weight" });
  expect(summary()).toBe("Last week's average was 178 lb.");
  expect(field("Weight today (lb)").required).toBe(true);

  press("Save weight");
  expect(screen.getByRole("textbox", { name: "Weight today (lb)", description: "Enter a weight from 56 to 881 lb, with up to 2 decimals." })).toBe(document.activeElement);
  expect(document.title).toBe("Error: Your workouts - LifeSync Workouts");
  expect(sent("PUT")).toBeUndefined();

  type("Weight today (lb)", "176,4");
  press("Save weight");
  await waitFor(() => { expect(screen.queryByLabelText("Weight today (lb)")).toBeNull(); });
  expect(sent("PUT")).toEqual(["/api/weights", { date: today, weight: 176.4, inKilograms: false, agreedTo: null }]);
  expect(summary()).toBe("Today: 176.4 lb. This week's average so far is 176.4 lb, 1.6 lb less than last week's 178 lb.");
  expect(document.title).toBe("Your workouts - LifeSync Workouts");
  await waitFor(() => { expect(document.activeElement?.textContent).toBe(summary()); });
});

test("moves focus to the first weight ever", async () => {
  open("/", signedIn, answers());
  await screen.findByRole("region", { name: "Your weight" });
  expect(summary()).toBeUndefined();
  type("Weight today (lb)", "176");
  press("Save weight");
  await waitFor(() => { expect(document.activeElement?.textContent).toBe("Today: 176 lb. This week's average so far is 176 lb."); });
});

test("says why today's weight wasn't saved, and keeps it", async () => {
  open("/", signedIn, { ...answers(), "/api/weights": () => new Response(null, { status: 500 }) });
  await screen.findByRole("region", { name: "Your weight" });
  type("Weight today (lb)", "176");
  press("Save weight");
  expect((await screen.findByRole("alert")).textContent).toBe("The weight wasn't saved. Try again in a moment.");
  expect(field("Weight today (lb)").value).toBe("176");
});

test("says what to do when the weights were stopped in another tab", async () => {
  const reason = "Your weight isn't tracked anymore. Reload the page to start again.";
  open("/", signedIn, { ...answers(), "/api/weights": () => Response.json({ errors: { program: [reason] } }, { status: 400 }) });
  await screen.findByRole("region", { name: "Your weight" });
  type("Weight today (lb)", "176");
  press("Save weight");
  expect((await screen.findByRole("alert")).textContent).toBe(`The weight wasn't saved. ${reason}`);
});

test("the start page only has a link for someone who didn't agree, and works without the weights", async () => {
  open("/", signedIn, answers({ isTracked: false }));
  expect((await screen.findByRole("link", { name: "Track your weight" })).getAttribute("href")).toBe("/weight");
  expect(screen.queryByRole("region", { name: "Your weight" })).toBeNull();
});

test("opens the start page when the weights can't be loaded", async () => {
  open("/", signedIn, { "/api/weights?from=2026-12-21": () => new Response(null, { status: 500 }) });
  await heading("Your workouts");
  expect(screen.queryByText(/weight/i)).toBeNull();
});

test("the first weight needs an agreement", async () => {
  open("/weight", signedIn, answers({ isTracked: false }));
  await heading("Track your weight");
  type("Weight (lb)", "180");
  press("Save weight");
  const box = screen.getByRole("checkbox", { name: /^I'm 18 or older, and I agree/, description: "You need to agree before anything can be stored." });
  expect(document.activeElement).toBe(box);
  expect(sent("PUT")).toBeUndefined();

  fireEvent.click(box);
  press("Save weight");
  await heading("Your weight");
  expect(sent("PUT")?.[1]).toEqual({ date: today, weight: 180, inKilograms: false, agreedTo: 2 });
  await waitFor(() => { expect(document.activeElement?.textContent).toBe("Saved for Wednesday, December 30, 2026: 180 lb."); });
  expect(screen.queryByRole("checkbox")).toBeNull();
  expect(field("Weight (lb)").value).toBe("");
});

test("adds a weight for an earlier day, also in the other unit", async () => {
  open("/weight", signedIn, answers({ weights: [lb("2026-12-22", 178)] }));
  await heading("Your weight");
  expect(field("Date").value).toBe(today);
  expect([field("Date").min, field("Date").max]).toEqual(["2000-01-01", today]);
  type("Date", "2026-12-31");
  type("Weight (lb)", "177");
  press("Save weight");
  expect(screen.getByLabelText("Date", { selector: "[aria-invalid]" })).toBe(document.activeElement);
  expect(screen.getByText("Choose today or an earlier date.")).toBeTruthy();

  type("Date", "2026-12-23");
  press("Use kilograms");
  expect(field("Weight (kg)").value).toBe("80.3");
  expect(screen.getByText("Dec 22, 2026: 80.7 kg")).toBeTruthy();
  press("Save weight");
  await screen.findByText("Dec 23, 2026: 80.3 kg");
  expect(sent("PUT")?.[1]).toEqual({ date: "2026-12-23", weight: 80.3, inKilograms: true, agreedTo: null });
});

test("a page that was left open goes on to the next day", async () => {
  open("/weight", signedIn, answers({ weights: [lb(today, 178)] }));
  await heading("Your weight");
  type("Date", "2026-12-29");
  type("Date", today); // Chosen, but still today.
  vi.setSystemTime(new Date(2026, 11, 31, 8));
  fireEvent(document, new Event("visibilitychange"));
  expect(field("Date").value).toBe("2026-12-31");
  type("Weight (lb)", "177");
  press("Save weight");
  await screen.findByText("Dec 31, 2026: 177 lb");
  expect(screen.getByText("Dec 30, 2026: 178 lb")).toBeTruthy();
});

test("deletes one weight", async () => {
  open("/weight", signedIn, { ...answers({ weights: [lb("2026-12-22", 178)] }), "/api/weights/2026-12-22": () => new Response(null, { status: 204 }) });
  fireEvent.click(await screen.findByRole("link", { name: "Delete Dec 22, 2026" }));
  await heading("Delete the weight of Dec 22, 2026?");
  press("Delete weight");
  await heading("Your weight");
  expect(fetch).toHaveBeenCalledWith("/api/weights/2026-12-22", { method: "DELETE" });
});

test("stops, and deletes all weights", async () => {
  open("/weight", signedIn, answers({ weights: [lb("2026-12-22", 178)] }));
  fireEvent.click(await screen.findByRole("link", { name: "Stop and delete all weights" }));
  await heading("Delete all your weights?");
  press("Delete weights");
  await heading("Your workouts");
  expect(fetch).toHaveBeenCalledWith("/api/weights", { method: "DELETE" });
});

test.each(["/weight/delete", "/weight/2026-12-22/delete"])("has nothing to delete at %s", async (address) => {
  open(address, signedIn, answers({ isTracked: false }));
  await heading("Page not found");
});
