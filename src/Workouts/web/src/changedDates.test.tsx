import { fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { added, card, field, heading, myProgram, open, press, push, sent, signedIn, type } from "./testApp";

const legs = { ...push, id: "2", title: "Leg day", movements: ["Squat"] };
const run = { ...push, id: "3", title: "Run", movements: ["Treadmill"] };
const eight = { sets: 3, targets: [{ reps: 8, repsTo: null, seconds: null, weight: 135, inKilograms: false }] };
const none = { sets: null, targets: [] };

type Changes = Record<string, string | null>;

/** A server that remembers which dates were changed. Its program has Leg day on Mondays, Wednesdays and Fridays. */
function serve(changes: Changes = {}, others: Record<string, (request?: RequestInit) => Response> = {}) {
  const state = { ...changes };
  const dates = ["2026-12-30", "2026-12-31", "2027-01-01", "2027-01-02", "2027-01-03", "2027-01-06"];
  const forDate = (date: string) => (request?: RequestInit) => {
    const { dayId } = JSON.parse(request?.body as string) as { dayId: string | null };
    state[date] = dayId;
    if (dayId === "2" && date === "2027-01-01") {
      Reflect.deleteProperty(state, date); // What the program says.
    }

    return Response.json({});
  };
  return {
    "/api/days": () => Response.json([push, legs, run]),
    "/api/program": () => Response.json({
      ...myProgram, since: "2026-12-21",
      changedDates: Object.entries(state).map(([date, dayId]) => ({ date, dayId })),
      weeks: [{ id: "w1", days: [1, 3, 5].map((weekday) => ({ weekday, dayId: "2", numbers: [eight] })) }],
    }),
    ...Object.fromEntries(dates.map((date) => [`/api/program/dates/${date}`, forDate(date)])),
    ...others,
  };
}

const title = () => card().getByRole("heading").textContent;
const dayOf = (weekday: string) => screen.getByRole("heading", { name: weekday }).parentElement;
const template = (name: string) => screen.getByRole("heading", { level: 2, name }).parentElement?.textContent;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) }); // A Wednesday.
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("changes one day, shows its card, and can go back to the program", async () => {
  open("/", signedIn, serve());
  await heading("Your workouts");
  press("Next day");
  press("Next day");
  fireEvent.click(card().getByRole("link", { name: "Change this day" }));

  await heading("Change Friday, January 1, 2027");
  expect(template("Leg day")).toContain("In your programSquatPlanned for this day");
  expect(screen.queryByRole("button", { name: "Choose Leg day" })).toBeNull();
  press("Choose Run");
  await heading("Your workouts");
  expect(sent("PUT")).toEqual(["/api/program/dates/2027-01-01", { programId: "p1", dayId: "3" }]);
  expect(title()).toBe("Friday");
  expect(card().getByText("Run")).toBeTruthy();
  expect(card().getByText("Changed for this day")).toBeTruthy();

  fireEvent.click(card().getByRole("link", { name: "Change this day" }));
  await heading("Change Friday, January 1, 2027");
  press("Choose Leg day");
  await heading("Your workouts");
  expect(title()).toBe("Friday");
  expect(card().getByText("Leg day")).toBeTruthy();
  expect(card().queryByText("Changed for this day")).toBeNull();
});

test("changes a day to rest, from the whole week", async () => {
  open("/week", signedIn, serve());
  await heading("This week");
  expect(screen.queryByRole("link", { name: "Change this day: Wednesday" })).toBeNull(); // Today.
  fireEvent.click(screen.getByRole("link", { name: "Change this day: Friday" }));
  await heading("Change Friday, January 1, 2027");
  press("Choose Rest");

  await heading("Your workouts");
  expect(sent("PUT")?.[1]).toEqual({ programId: "p1", dayId: null });
  expect(card().getByText("Rest")).toBeTruthy();
  expect(card().getByText("Changed for this day")).toBeTruthy();
});

test("goes back to the card without changing anything", async () => {
  open("/week/2027-01-02", signedIn, serve());
  await heading("Change Saturday, January 2, 2027");
  fireEvent.click(screen.getByRole("link", { name: "Cancel" }));

  await heading("Your workouts");
  expect(title()).toBe("Saturday");
  expect(sent("PUT")).toBeUndefined();
});

test("starts with today again the next day, whatever the browser remembers", async () => {
  const router = open("/week/2027-01-02", signedIn, serve());
  await heading("Change Saturday, January 2, 2027");
  vi.setSystemTime(new Date(2026, 11, 31, 12));
  await router.navigate("/", { state: { card: "2027-01-02", today: "2026-12-30" } });

  await heading("Your workouts");
  expect(title()).toBe("Today, Thursday");
});

test("shows a changed day in the whole week, with the numbers that the program has for its template", async () => {
  open("/week", signedIn, serve({ "2027-01-01": null, "2027-01-02": "2", "2027-01-03": "3" }));
  await heading("This week");

  expect(dayOf("Friday")?.textContent).toContain("RestChanged for this day");
  expect(dayOf("Saturday")?.textContent).toContain("Leg dayChanged for this daySquat: 3 sets of 8 at 135 lb");
  expect(dayOf("Sunday")?.textContent).toContain("RunChanged for this dayTreadmillChange"); // Isn't in the program, so it has no numbers.
  expect(dayOf("Monday")?.textContent).not.toContain("Changed");
});

test.each(["2026-12-30", "2026-12-29", "2027-01-07", "2027-02-31", "tomorrow"])("can't change %s", async (date) => {
  open(`/week/${date}`, signedIn, serve());

  await heading("Page not found");
});

test("can change the last day that the start page shows", async () => {
  open("/week/2027-01-06", signedIn, serve());

  await heading("Change Wednesday, January 6, 2027");
});

test("says why a day wasn't changed, and stays there", async () => {
  const refused = () => Response.json({ errors: { program: ["You have switched to another program. Reload the page, and choose again."] } }, { status: 400 });
  open("/week/2027-01-01", signedIn, serve({}, { "/api/program/dates/2027-01-01": refused }));
  await heading("Change Friday, January 1, 2027");
  press("Choose Run");

  const alert = await screen.findByRole("alert");
  expect(alert.textContent).toContain("You have switched to another program.");
  expect(document.activeElement).toBe(alert);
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

test("says which days go back to the program when their template is deleted", async () => {
  open("/days/1/delete", signedIn, serve({ "2026-12-29": "1", "2027-01-01": "1", "2027-01-02": "3" }));
  await heading("Delete Push A?");

  expect(screen.getByText("You chose it for Friday, January 1, 2027. That day goes back to your program.")).toBeTruthy();
});
