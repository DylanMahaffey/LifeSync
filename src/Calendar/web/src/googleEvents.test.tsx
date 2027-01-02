import { render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import type { GoogleEvent } from "./googleEvents";
import { routes } from "./routes";

const workouts = { url: "https://workouts.test/", days: [{ date: "2026-12-28", isBeforeProgram: false, sessions: [{ title: "Push", status: "Done", workoutId: "1" }] }] };

function open(answer: () => Response | Promise<Response>) {
  const fetch = vi.fn((address: string) => Promise.resolve(
    address === "/api/me" ? Response.json({ name: "Ada Lovelace", username: "ada" })
    : address.startsWith("/api/google/events") ? answer()
    : Response.json(workouts)));
  vi.stubGlobal("fetch", fetch);
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: ["/"] })} />);
  return fetch;
}

const event = (title: string | null, firstDate: string, startTime: string | null, lastDate: string, endTime: string | null, url: string | null = null): GoogleEvent =>
  ({ title, url, firstDate, startTime, lastDate, endTime });
const connected = (...events: GoogleEvent[]) => () => Response.json({ status: "Connected", events, isIncomplete: false });
const readDays = () => screen.getAllByRole("listitem").map((day) => [...day.querySelectorAll(".summary")].map((line) => line.textContent.replaceAll("\u202f", " ")));

beforeEach(() => { vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 31, 12) }); });
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("shows each day's events after its workouts, with those of the whole day first", async () => {
  open(connected(
    event("Dentist", "2026-12-28", "09:30:00", "2026-12-28", "10:00:00", "https://www.google.com/calendar/event?eid=1"),
    event("Holiday", "2026-12-28", null, "2026-12-29", null),
    event("Reminder", "2026-12-28", "08:00:00", "2026-12-28", "08:00:00"),
    event(null, "2026-12-30", "22:00:00", "2026-12-30", "00:00:00"),
  ));
  expect((await screen.findByRole("link", { name: "Dentist" })).getAttribute("href")).toBe("https://www.google.com/calendar/event?eid=1");
  expect(readDays()).toEqual([
    ["Done: Push", "All day: Holiday", "8:00 AM: Reminder", "9:30 AM to 10:00 AM: Dentist"],
    ["All day: Holiday"],
    ["10:00 PM to 12:00 AM: No title"],
    [], [], [], [],
  ]);
  expect(screen.getByRole("link", { name: "Google Calendar" })).toBeTruthy();
  expect(screen.queryByRole("link", { name: "Connect Google Calendar" })).toBeNull();
});

test("shows an event on every day that it covers, also from another week", async () => {
  open(connected(
    event("Early", "2026-12-31", "01:00:00", "2026-12-31", "02:00:00"),
    event("Trip", "2026-12-27", "20:00:00", "2026-12-29", "06:00:00"),
    event("Party", "2026-12-30", "20:00:00", "2026-12-31", "03:00:00"),
    event("Retreat", "2027-01-02", "12:00:00", "2027-01-03", "00:00:00"),
  ));
  await screen.findAllByText("All day: Trip");
  expect(readDays()).toEqual([
    ["Done: Push", "All day: Trip"], ["Until 6:00 AM: Trip"], ["From 8:00 PM: Party"], ["Until 3:00 AM: Party", "1:00 AM to 2:00 AM: Early"],
    [], ["From 12:00 PM: Retreat"], ["All day: Retreat"],
  ]);
});

test("asks for the week in the time zone where the person is", async () => {
  const fetch = open(connected());
  await screen.findByRole("link", { name: "Google Calendar" });
  expect(fetch).toHaveBeenCalledWith(`/api/google/events?from=2026-12-28&zone=${encodeURIComponent(Intl.DateTimeFormat().resolvedOptions().timeZone)}`);
});

test("lets someone whose access ended connect again", async () => {
  open(() => Response.json({ status: "Expired", events: [] }));
  const form = (await screen.findByRole("button", { name: "Connect Google Calendar again" })).closest("form");
  expect([form?.method, form?.getAttribute("action")]).toEqual(["post", "/google/connect"]);
  expect(screen.getByRole("status").textContent).toContain("can no longer read them");
});

test("says when a chosen calendar is gone, and still shows the other events", async () => {
  open(() => Response.json({ status: "Connected", events: [event("Dentist", "2026-12-28", null, "2026-12-28", null)], isIncomplete: true }));
  expect((await screen.findByRole("link", { name: "Choose your calendars again" })).getAttribute("href")).toBe("/google");
  expect(screen.getByText("All day: Dentist")).toBeTruthy();
});

test("offers nothing about Google when the server has no settings for it", async () => {
  open(() => Response.json({ status: "NotAvailable", events: [] }));
  await screen.findByRole("link", { name: "Push" });
  await vi.waitFor(() => { expect(screen.queryByText("Loading your events…")).toBeNull(); });
  expect(screen.queryByText(/Google/)).toBeNull();
});

test.each([
  ["Google doesn't answer", () => new Response(null, { status: 502 }), "can't be shown right now"],
  ["the server can't be reached", () => Promise.reject(new TypeError("Failed to fetch")), "can't be shown right now"],
  ["Google is slow", () => new Promise<Response>(() => undefined), "Loading your events"],
])("still shows the workouts when %s", async (_, answer, message) => {
  open(answer);
  expect(await screen.findByText(message, { exact: false })).toBeTruthy();
  expect(await screen.findByRole("link", { name: "Push" })).toBeTruthy();
});
