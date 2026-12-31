import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { added, field, heading, myProgram, open, press, push, savedProgram, savedWeeks, sent, signedIn, type } from "./testApp";

const mine = { id: "p1", name: "My program", isCurrent: true, weeks: 1, firstWeekId: "w1", dayIds: ["1"] };
const cut = { id: "p2", name: "Cut", isCurrent: false, weeks: 2, firstWeekId: "c1", dayIds: ["1"] };
const list = () => Response.json([mine, cut]);
const gone = () => new Response(null, { status: 204 });

/** The other program, with a workout on the Monday of its second week. */
const openCut = (isCurrent = false) => () => Response.json({
  ...myProgram, id: "p2", name: "Cut", isCurrent, weeks: [{ id: "c1", days: [] }, { id: "c2", days: [{ weekday: 1, dayId: "1", numbers: [] }] }],
});
const openCutEmpty = () => Response.json({ ...myProgram, id: "p2", name: "Cut", weeks: [{ id: "c1", days: [] }] });
const answers = { "/api/programs": list, "/api/program/weeks/c1": openCut(), "/api/program/weeks/c2": openCut() };

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) }); // A Wednesday.
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("lists every program, and says which one is current", async () => {
  open("/program", signedIn, answers);
  await heading("My program");
  fireEvent.click(screen.getByRole("link", { name: "All programs" }));
  await heading("All programs");

  expect(screen.getAllByRole("listitem").map((item) => within(item).getByRole("heading").nextElementSibling?.textContent)).toEqual(["Current program, 1 week", "2 weeks"]);
  expect(screen.getAllByRole("link", { name: /^Rename/ }).map((link) => link.getAttribute("aria-label"))).toEqual(["Rename My program", "Rename Cut"]);
  expect(screen.getAllByRole("link", { name: /^Delete/ }).map((link) => link.getAttribute("aria-label"))).toEqual(["Delete Cut"]);
  fireEvent.click(screen.getByRole("link", { name: "Cut" }));
  await heading("Cut: week 1");
});

test("creates an empty program, and opens it", async () => {
  open("/programs/new", signedIn, { ...answers, "/api/programs": (request) => request ? Response.json({ id: "c1" }) : list() });
  await heading("Create a program");
  press("Save program");
  expect(document.getElementById("name-error")?.textContent).toBe("Enter a name.");
  expect(document.activeElement).toBe(field("Name"));

  type("Name", "Cut");
  press("Save program");
  await heading("Cut: week 1");
  expect(added()).toEqual([{ id: expect.any(String) as string, name: "Cut", copyOf: null }]);
});

test("creates a copy of another program", async () => {
  open("/programs/new", signedIn, { ...answers, "/api/programs": (request) => request ? Response.json({ id: "c1" }) : list() });
  await heading("Create a program");
  type("Name", "Cut");
  type("Copy another program", "p1");
  press("Save program");

  await heading("Cut: week 1");
  expect(added()).toEqual([{ id: expect.any(String) as string, name: "Cut", copyOf: "p1" }]);
});

test("keeps the ID of a program when it is saved again, unless it copies another one", async () => {
  let isLost = true;
  open("/programs/new", signedIn, { ...answers, "/api/programs": (request) => !request ? list() : isLost ? Response.error() : Response.json({ id: "c1" }) });
  await heading("Create a program");
  const saveAs = async (name: string, copyOf: string) => {
    const tries = added().length;
    type("Name", name);
    type("Copy another program", copyOf);
    press("Save program");
    await waitFor(() => { expect(added()).toHaveLength(tries + 1); });
    await waitFor(() => { expect(screen.queryByRole("button", { name: "Save program" })).toBeTruthy(); });
  };
  await saveAs("Cot", "");
  await saveAs("Cot", "p1");
  isLost = false;
  type("Name", "Cut");
  type("Copy another program", "");
  press("Save program");

  await heading("Cut: week 1");
  const [empty, copy, again] = added();
  expect(copy?.id).not.toBe(empty?.id);
  expect(again).toEqual({ id: empty?.id, name: "Cut", copyOf: null });
});

test("lists the programs after the choices before it are saved", async () => {
  const saved: string[] = [];
  let finishChoice = () => { /* Set when the choice is sent. */ };
  open("/program/c1", signedIn, { ...answers, "/api/programs": () => {
    saved.push("list");
    return list();
  } });
  await heading("Cut: week 1");
  const usual = vi.mocked(fetch).getMockImplementation();
  vi.mocked(fetch).mockImplementation((address, request) => address === "/api/program/weeks/c1/2"
    ? new Promise((done) => { finishChoice = () => { saved.push("choice"); done(new Response(null, { status: 204 })); }; })
    : usual?.(address, request) ?? Promise.reject(new Error()));

  type("Tuesday", "1");
  fireEvent.click(screen.getByRole("link", { name: "All programs" }));
  await waitFor(() => { expect(vi.mocked(fetch).mock.calls.some(([address]) => address === "/api/program/weeks/c1/2")).toBe(true); });
  await new Promise((done) => { setTimeout(done, 20); });
  expect(saved).toEqual([]);
  finishChoice();
  await heading("All programs");
  expect(saved).toEqual(["choice", "list"]);
});

test("says that the current program is still empty, by its name", async () => {
  open("/", signedIn, { "/api/program": openCutEmpty });
  await heading("Your workouts");

  expect(screen.getByText(/^Cut has no workouts yet\./)).toBeTruthy();
  expect(screen.getByRole("link", { name: "Set up your program" }).getAttribute("href")).toBe("/program/c1");
});

test("keeps the form when a program can't be created, and says why", async () => {
  open("/programs/new", signedIn, { "/api/programs": (request) => request ? Response.json({ errors: { program: ["You can have up to 50 programs."] } }, { status: 400 }) : list() });
  await heading("Create a program");
  type("Name", "Cut");
  press("Save program");

  expect((await screen.findByRole("alert")).textContent).toBe("The program wasn't saved. You can have up to 50 programs.");
  expect(field("Name").value).toBe("Cut");
});

test("switches to another program, from its first week", async () => {
  let isCurrent = false;
  open("/program/c2", signedIn, { ...answers, "/api/program/weeks/c2": () => openCut(isCurrent)(), "/api/programs/p2/current": () => {
    isCurrent = true;
    return Response.json({ id: "c1" });
  } });
  await heading("Cut: week 2");
  expect(screen.getByText(/^This isn't your current program/)).toBeTruthy();
  expect(screen.queryByText(/\(now\)/)).toBeNull();
  expect(screen.queryByRole("button", { name: "Make this the current week" })).toBeNull();
  press("Switch to this program");

  expect(await screen.findByRole("link", { name: "Week 1 (now)" })).toBeTruthy();
  expect(sent("PUT")).toEqual(["/api/programs/p2/current", { today: "2026-12-30" }]);
  await waitFor(() => { expect(document.activeElement?.textContent).toBe("Week 2 of 2"); });
  expect(screen.queryByRole("button", { name: "Switch to this program" })).toBeNull();
  expect(screen.getByRole("button", { name: "Make this the current week" })).toBeTruthy();
});

test("can switch to an empty program without having any day templates", async () => {
  open("/program/c1", signedIn, { "/api/days": () => Response.json([]), "/api/program/weeks/c1": () => Response.json({ ...myProgram, name: "Cut", isCurrent: false, weeks: [{ id: "c1", days: [] }] }) });
  await heading("Cut");

  expect(screen.getByRole("button", { name: "Switch to this program" })).toBeTruthy();
});

test("adds a week to the program that is open", async () => {
  open("/program/c1", signedIn, { ...answers, "/api/program/weeks": () => Response.json({ id: "c2" }) });
  await heading("Cut: week 1");
  press("Add a week");

  await heading("Cut: week 2");
  expect(sent("POST")).toEqual(["/api/program/weeks", { programId: "p2", lastWeekId: "c2", today: "2026-12-30" }]);
});

test("stays in the same program after deleting a week", async () => {
  open("/program/c2", signedIn, { ...answers, "/api/program/weeks/c2?today=2026-12-30": gone });
  await heading("Cut: week 2");
  fireEvent.click(screen.getByRole("link", { name: "Delete week 2" }));
  await heading("Delete week 2?");
  press("Delete week");

  await heading("Cut: week 1");
});

test("renames a program", async () => {
  open("/programs", signedIn, { ...answers, "/api/programs/p2": () => Response.json({ name: "Bulk" }) });
  await heading("All programs");
  fireEvent.click(screen.getByRole("link", { name: "Rename Cut" }));
  await heading("Rename Cut");
  expect(field("Name").value).toBe("Cut");
  expect(screen.queryByLabelText("Copy another program")).toBeNull();
  type("Name", "Bulk");
  press("Save program");

  await heading("All programs");
  expect(sent("PUT")).toEqual(["/api/programs/p2", { name: "Bulk" }]);
});

test("asks before deleting a program", async () => {
  open("/programs", signedIn, { ...answers, "/api/programs/p2": gone });
  await heading("All programs");
  fireEvent.click(screen.getByRole("link", { name: "Delete Cut" }));
  await heading("Delete Cut?");
  expect(screen.getByText(/^It has 2 weeks\./)).toBeTruthy();
  press("Delete program");

  await heading("All programs");
  expect(vi.mocked(fetch).mock.calls).toContainEqual(["/api/programs/p2", { method: "DELETE" }]);
});

test.each(["/programs/p3/edit", "/programs/p3/delete"])("shows that %s doesn't exist", async (address) => {
  open(address, signedIn, answers);
  await heading("Page not found");
});

test("names the other programs before deleting a day template that is in them", async () => {
  open("/days/1/delete", signedIn, { ...answers, "/api/program": savedProgram({ weekday: 1, dayId: "1" }) });
  await heading("Delete Push A?");

  expect(screen.getByText("It is in your program on Monday. That becomes a rest day.")).toBeTruthy();
  expect(screen.getByText("It also leaves rest days in Cut.")).toBeTruthy();
});

test("plans workouts from the current program only", async () => {
  open("/", signedIn, { ...answers, "/api/days": () => Response.json([push]), "/api/program": savedWeeks("2026-12-28", [{ weekday: 3, dayId: "1" }]) });
  await heading("Your workouts");

  expect(screen.getByText("My program")).toBeTruthy();
  expect(screen.getByRole("button", { name: "Start session" })).toBeTruthy();
});
