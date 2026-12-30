import { fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import type { Goal, GoalState } from "./goal";
import { field, heading, open, press, sent, signedIn, type } from "./testApp";

const calculated: Goal["calculated"] = {
  resting: 1760, burned: 2810, calories: 2560, isLowest: false, proteinFrom: 130, proteinTo: 175,
  proteinPerKilogramFrom: 1.6, proteinPerKilogramTo: 2.2, proteinWeight: 80, isProteinWeightLower: false,
};
const saved: Goal = {
  updatedAtUtc: "first",
  kind: "LoseWeight", pace: "Gentle", birthYear: 1990, height: 180, weight: 80, inKilograms: true, activity: "Moderate", formula: "Average",
  calculated, lowestCalories: 1500, own: { calories: null, proteinFrom: null, proteinTo: null },
};

/** The server's answers for someone with this goal. */
const answers = (goal: Goal | null, state: Partial<GoalState> = {}) => ({
  "/api/goal": (request?: RequestInit) => request?.method === "DELETE" ? new Response(null, { status: 204 })
    : Response.json(request ? saved : { isHidden: false, usesKilograms: false, goal, ...state }),
  "/api/goal/numbers": () => Response.json({}),
  "/api/goal/hidden": () => Response.json({ isHidden: true }),
});

const check = (label: string | RegExp) => { fireEvent.click(screen.getByRole("checkbox", { name: label })); };
const isAdult = /^I'm 18 or older/;
const agrees = /^I agree/;

function fillIn() {
  type("Height (feet)", "5");
  type("Height (inches)", "10");
  type("Weight (lb)", "176.5");
  type("Year of birth", "2008"); // Old enough, in 2026.
  type("Activity", "Moderate");
  type("Formula for calories", "ForWomen");
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) });
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("asks for a goal on the start page, and starts with the one that was chosen", async () => {
  open("/", signedIn, answers(null));
  await screen.findByRole("region", { name: "What's your goal?" });
  expect([...document.querySelectorAll(".choices a")].map(({ textContent }) => textContent))
    .toEqual(["Lose weight", "Lose fat and build muscle", "Maintain my physique", "Build muscle"]);

  fireEvent.click(screen.getByRole("link", { name: "Build muscle" }));
  await heading("Set a goal");
  expect(field("Goal").value).toBe("BuildMuscle");
  expect(screen.queryByLabelText("Pace")).toBeNull(); // Only for losing weight.
  type("Goal", "LoseWeight");
  expect(field("Pace").value).toBe("Gentle");
});

test("stops asking after Not now, and leaves a link", async () => {
  let isHidden = false;
  open("/", signedIn, {
    "/api/goal": () => Response.json({ isHidden, usesKilograms: false, goal: null }),
    "/api/goal/hidden": () => { isHidden = true; return Response.json({ isHidden }); },
  });
  await screen.findByRole("region", { name: "What's your goal?" });
  expect(screen.queryByRole("link", { name: "Set a goal" })).toBeNull();
  press("Not now");

  await waitFor(() => { expect(screen.queryByRole("region", { name: "What's your goal?" })).toBeNull(); });
  expect(sent("PUT")).toEqual(["/api/goal/hidden", { isHidden: true }]);
  expect(document.activeElement).toBe(await heading("Your workouts"));
  expect(screen.getByRole("link", { name: "Set a goal" })).toBeTruthy();
});

test("says why Not now didn't work", async () => {
  open("/", signedIn, { ...answers(null), "/api/goal/hidden": () => new Response(null, { status: 500 }) });
  await screen.findByRole("region", { name: "What's your goal?" });
  press("Not now");
  expect((await screen.findByRole("alert")).textContent).toBe("The choice wasn't saved. Try again in a moment.");
});

test("shows the start page without a goal when it can't be loaded", async () => {
  open("/", signedIn, { "/api/goal": () => new Response(null, { status: 500 }) });
  await heading("Your workouts");
  expect(screen.queryByText(/goal/i)).toBeNull();
});

test("saves a new goal with the agreement", async () => {
  open("/goal/edit", signedIn, answers(null));
  await heading("Set a goal");
  type("Goal", "LoseWeight");
  type("Pace", "Standard");
  fillIn();
  check(isAdult);
  check(agrees);
  press("Save goal");

  await waitFor(() => { expect(sent("PUT")).toBeTruthy(); });
  expect(sent("PUT")).toEqual(["/api/goal", {
    kind: "LoseWeight", pace: "Standard", birthYear: 2008, height: 177.8, weight: 176.5, inKilograms: false,
    activity: "Moderate", formula: "ForWomen", canUseNumbers: true, agreedTo: 2, updatedAtUtc: null,
  }]);
});

test("says what is missing, and sends nothing without the agreement", async () => {
  open("/goal/edit", signedIn, answers(null));
  await heading("Set a goal");
  press("Save goal");
  expect(screen.getAllByText(/./, { selector: ".field-validation-error" })).toHaveLength(8);
  expect(document.activeElement).toBe(field("Goal"));

  type("Goal", "Maintain");
  fillIn();
  check(isAdult);
  press("Save goal");
  expect(document.activeElement).toBe(screen.getByRole("checkbox", { name: agrees, description: "You need to agree before anything can be stored." }));
  expect(sent("PUT")).toBeUndefined();
});

test.each([
  ["Year of birth", "2009", "These numbers are only for adults."],
  ["Year of birth", "90", "Enter a year like 1990."],
  ["Height (feet)", "2", "Enter a height from 3 feet 4 inches to 8 feet 2 inches."],
  ["Height (feet)", "8", "Enter a height from 3 feet 4 inches to 8 feet 2 inches."], // And 10 inches.
  ["Height (inches)", "12", "Enter a whole number from 0 to 11."],
  ["Weight (lb)", "55.1", "Enter a weight from 56 to 881 lb, with up to 2 decimals."], // 24.99 kg, which isn't rounded up to 25.
  ["Weight (lb)", "881.9", "Enter a weight from 56 to 881 lb, with up to 2 decimals."], // 400.02 kg, which isn't rounded down to 400.
])("refuses %s %s", async (label, value, message) => {
  open("/goal/edit", signedIn, answers(null));
  await heading("Set a goal");
  fillIn();
  type(label, value);
  press("Save goal");
  expect(field(label).getAttribute("aria-invalid")).toBe("true");
  expect(screen.getByRole("textbox", { name: label, description: message })).toBeTruthy();
});

test("changes the height and weight to the other units and back", async () => {
  open("/goal/edit", signedIn, answers(null));
  await heading("Set a goal");
  fillIn();
  press("Use centimeters and kilograms");
  expect([field("Height (cm)").value, field("Weight (kg)").value]).toEqual(["178", "80.1"]);
  press("Use feet and pounds");
  expect([field("Height (feet)").value, field("Height (inches)").value, field("Weight (lb)").value]).toEqual(["5", "10", "176.5"]);

  type("Weight (lb)", "heavy"); // Can't be read, so it stays.
  press("Use centimeters and kilograms");
  expect(field("Weight (kg)").value).toBe("heavy");

  type("Height (cm)", ""); // The old height in feet doesn't come back.
  press("Use feet and pounds");
  expect([field("Height (feet)").value, field("Height (inches)").value]).toEqual(["", ""]);
});

test("shows the numbers and how they were calculated", async () => {
  open("/", signedIn, answers(saved));
  await heading("Your workouts");
  expect(document.querySelector(".goal")?.textContent).toBe("Lose weight: 2,560 calories and 130 to 175 g of protein a day");
  fireEvent.click(screen.getByRole("link", { name: "Lose weight" }));

  await heading("Your goal: Lose weight");
  expect(screen.getAllByRole("heading", { level: 2 }).map(({ textContent }) => textContent)).toEqual(["2,560 calories a day", "130 to 175 g of protein a day", "How this is calculated"]);
  expect(screen.getByText(/burns about 1,760 calories a day. With your activity, it's about 2,810/)).toBeTruthy();
  expect(screen.getByText("To lose weight at this pace, you eat 250 fewer.")).toBeTruthy();
  expect(screen.queryByText(/You chose your own/)).toBeNull();
});

test("explains the limits, and shows someone's own numbers", async () => {
  open("/goal", signedIn, answers({
    ...saved,
    calculated: { ...calculated, calories: 1500, isLowest: true, proteinWeight: 97, isProteinWeightLower: true },
    own: { calories: 1800, proteinFrom: 120, proteinTo: 120 },
  }));
  await heading("Your goal: Lose weight");
  expect(screen.getByRole("heading", { name: "1,800 calories a day" })).toBeTruthy();
  expect(screen.getByRole("heading", { name: "120 g of protein a day" })).toBeTruthy();
  expect(screen.getByText("You chose your own numbers. Calculated for you: 1,500 calories and 130 to 175 g of protein.")).toBeTruthy();
  expect(screen.getByText(/less than 1,500 calories, which needs a doctor's advice, so you get 1,500/)).toBeTruthy();
  expect(screen.getByText(/for 97 kg\. You weigh more/)).toBeTruthy();
});

test("changes a goal without agreeing again", async () => {
  open("/goal/edit", signedIn, answers(saved));
  await heading("Change your goal");
  expect([field("Height (cm)").value, field("Weight (kg)").value, field("Year of birth").value]).toEqual(["180", "80", "1990"]);
  expect(screen.queryByRole("checkbox", { name: agrees })).toBeNull();
  check(isAdult);
  type("Goal", "BuildMuscle");
  press("Save goal");
  await heading("Your goal: Lose weight"); // What this server always answers.
  expect(sent("PUT")?.[1]).toMatchObject({ kind: "BuildMuscle", pace: null, height: 180, weight: 80, inKilograms: true, agreedTo: null, updatedAtUtc: "first" });
});

test("changes the numbers", async () => {
  open("/goal/numbers", signedIn, answers(saved));
  await heading("Change your numbers");
  type("Calories a day", "1499");
  type("Protein from (g)", "150");
  press("Save numbers");
  expect(screen.getByText("Enter a whole number from 1,500 to 10,000. Fewer calories need a doctor's advice.")).toBeTruthy();
  expect(screen.getByText("Fill in both numbers, or leave both empty.")).toBeTruthy();
  type("Protein to (g)", "140");
  press("Save numbers");
  expect(screen.getByText("Enter 150 or more.")).toBeTruthy();

  type("Calories a day", "");
  type("Protein to (g)", "160");
  press("Save numbers");
  await heading("Your goal: Lose weight");
  expect(sent("PUT")).toEqual(["/api/goal/numbers", { updatedAtUtc: "first", numbers: { calories: null, proteinFrom: 150, proteinTo: 160 } }]);
});

test("deletes the goal and what it was calculated from", async () => {
  open("/goal/delete", signedIn, answers(saved));
  await heading("Delete your goal?");
  expect(screen.getByText(/Your answers are deleted too/)).toBeTruthy();
  press("Delete goal");
  await heading("Your workouts");
  expect(fetch).toHaveBeenCalledWith("/api/goal", { method: "DELETE" });
});

test.each(["/goal", "/goal/numbers", "/goal/delete"])("asks for a goal first at %s", async (address) => {
  open(address, signedIn, answers(null));
  await heading("Set a goal");
});
