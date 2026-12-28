import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

type Answer = (request?: RequestInit) => Response;

const push = { id: "1", title: "Push A", movements: ["Bench Press", "Dips", "Pushups"], updatedAtUtc: "2026-12-27T10:00:00Z" };

const signedIn = () => Response.json({ name: "Ada Lovelace", username: "ada" });
const signedOut = () => Response.json({ name: null, username: null });

function open(address: string, me: Answer, answers: Record<string, Answer> = {}) {
  const all: Record<string, Answer> = { "/api/me": me, "/api/movements": () => Response.json(["Bulgarian split squat"]), "/api/days": () => Response.json([push]), "/api/days/1": () => Response.json(push), ...answers };
  vi.stubGlobal("fetch", vi.fn((url: string, request?: RequestInit) =>
    Promise.resolve().then(() => all[url]?.(request) ?? new Response(null, { status: 404 }))));
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [address] })} />);
}

afterEach(() => {
  vi.unstubAllGlobals();
});

const heading = (name: string) => screen.findByRole("heading", { level: 1, name });
const press = (name: string) => { fireEvent.click(screen.getByRole("button", { name })); };
const field = (label: string) => screen.getByLabelText<HTMLInputElement>(label);
const type = (label: string, value: string) => { fireEvent.change(field(label), { target: { value } }); };
const movements = () => screen.getAllByLabelText<HTMLInputElement>(/^Movement \d+$/).map(({ value }) => value);

/** What was sent with this method: the address, and the content. */
function sent(method: string) {
  const call = vi.mocked(fetch).mock.calls.find(([, request]) => request?.method === method);
  return call && [call[0], JSON.parse(call[1]?.body as string)];
}

test("asks someone who isn't signed in to sign in or create an account", async () => {
  open("/", signedOut);

  expect(await screen.findByRole("link", { name: "Sign in" })).toBeTruthy();
  expect(screen.getByRole("link", { name: "Create an account" })).toBeTruthy();
  expect(screen.queryByText("Day templates")).toBeNull();
  expect(vi.mocked(fetch).mock.calls.map(([address]) => address)).toEqual(["/api/me"]);
  expect(document.title).toBe("LifeSync Workouts");
});

test("shows someone without day templates how to start", async () => {
  open("/", signedIn, { "/api/days": () => Response.json([]) });

  await heading("Your workouts");
  expect(screen.getByText(/You don't have any day templates yet/)).toBeTruthy();
  expect(screen.getByRole("link", { name: "Create a day template" }).getAttribute("href")).toBe("/days/new");
  expect(document.title).toBe("Your workouts - LifeSync Workouts");
});

test("lists each day template with its movements in order", async () => {
  open("/", signedIn);

  const list = await screen.findByRole("heading", { level: 3, name: "Push A" });
  const items = within(list.closest("li") as HTMLElement).getAllByRole("listitem");
  expect(items.map(({ textContent }) => textContent)).toEqual(push.movements);
  expect(screen.queryByText(/You don't have any/)).toBeNull();
});

test("saves a new day template without its empty rows", async () => {
  open("/days/new", signedIn, { "/api/days": (request) => request?.method === "POST" ? Response.json({ id: "2" }, { status: 201 }) : Response.json([push]) });
  await heading("Create a day template");

  type("Title", "Leg day");
  type("Movement 1", "bulgarian");
  fireEvent.click(screen.getByRole("option", { name: "Bulgarian split squat" }));
  press("Add a movement");
  expect(document.activeElement).toBe(field("Movement 2"));
  press("Add a movement");
  type("Movement 3", " My own machine ");
  press("Save day template");

  await heading("Your workouts");
  expect(sent("POST")).toEqual(["/api/days", { title: "Leg day", movements: ["Bulgarian split squat", "My own machine"] }]);
});

test("adds the next movement with Enter, and doesn't save the day yet", async () => {
  open("/days/1/edit", signedIn);
  await heading("Edit Push A");

  type("Movement 1", "Flyes");
  fireEvent.keyDown(field("Movement 1"), { key: "Enter" });
  expect(movements()).toEqual(["Flyes", "", "Dips", "Pushups"]);
  expect(document.activeElement).toBe(field("Movement 2"));
  expect(screen.queryByRole("listbox")).toBeNull();
  expect(sent("PUT")).toBeUndefined();
});

test("asks for a title and a movement, and moves focus to the first that is missing", async () => {
  open("/days/new", signedIn);
  await heading("Create a day template");
  expect(field("Movement 1").required).toBe(true);

  press("Save day template");
  expect(document.activeElement).toBe(field("Title"));
  expect(screen.getByText("Enter a title.")).toBeTruthy();
  expect(screen.getByText("Enter at least one movement.")).toBeTruthy();
  expect(document.title).toBe("Error: Create a day template - LifeSync Workouts");

  type("Title", "Leg day");
  press("Save day template");
  expect(document.activeElement).toBe(field("Movement 1"));
  expect(sent("POST")).toBeUndefined();
});

test("still suggests the app's own movements when the person's can't be loaded", async () => {
  open("/days/new", signedIn, { "/api/movements": () => new Response(null, { status: 500 }) });
  await heading("Create a day template");

  type("Movement 1", "hamstring stretch");
  expect(screen.getByRole("option", { name: "Hamstring Stretch" })).toBeTruthy();
});

test("moves movements up and down, keeps focus on a button that is left, and says where it went", async () => {
  open("/days/1/edit", signedIn);
  await heading("Edit Push A");
  expect(screen.queryByRole("button", { name: "Move up movement 1" })).toBeNull();
  expect(screen.queryByRole("button", { name: "Move down movement 3" })).toBeNull();

  press("Move down movement 1");
  expect(movements()).toEqual(["Dips", "Bench Press", "Pushups"]);
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Move down movement 2" }));
  expect(screen.getByText("Bench Press is now movement 2.")).toBeTruthy();

  press("Move down movement 2");
  expect(movements()).toEqual(["Dips", "Pushups", "Bench Press"]);
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Move up movement 3" }));

  press("Move up movement 3");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Move up movement 2" }));
  press("Move up movement 2");
  expect(movements()).toEqual(["Bench Press", "Dips", "Pushups"]);
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Move down movement 1" }));
});

test("saves an edited day template as the version that was opened", async () => {
  open("/", signedIn, { "/api/days/1": () => Response.json(push) });
  fireEvent.click(await screen.findByRole("link", { name: "Edit Push A" }));
  await heading("Edit Push A");

  press("Remove movement 2");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Add a movement" }));
  press("Remove movement 2");
  expect(screen.queryByRole("button", { name: /^Remove/ })).toBeNull(); // One is always left.
  press("Save day template");

  await heading("Your workouts");
  expect(sent("PUT")).toEqual(["/api/days/1", { updatedAtUtc: push.updatedAtUtc, day: { title: "Push A", movements: ["Bench Press"] } }]);
});

test.each([
  [409, "This day template was changed somewhere else"],
  [404, "This day template has been deleted"],
])("keeps the changes when the server answers %i to an edit", async (status, message) => {
  open("/days/1/edit", signedIn, { "/api/days/1": (request) => request ? new Response(null, { status }) : Response.json(push) });
  await heading("Edit Push A");
  type("Title", "Push B");
  press("Save day template");

  expect((await screen.findByRole("alert")).textContent).toContain(message);
  expect(field("Title").value).toBe("Push B");
});

test("copies the movements of another day into a new one, and saves it as a new day template", async () => {
  open("/days/new", signedIn, { "/api/days": (request) => request?.method === "POST" ? Response.json({ id: "2" }, { status: 201 }) : Response.json([push]) });
  await heading("Create a day template");
  type("Title", "Push B");

  type("Copy from another day", "1");
  expect(movements()).toEqual(push.movements);
  expect(field("Title").value).toBe("Push B");
  expect(screen.getByText("The movements of Push A are filled in.")).toBeTruthy();
  expect(sent("POST")).toBeUndefined();

  press("Remove movement 2");
  press("Save day template");
  await heading("Your workouts");
  expect(sent("POST")).toEqual(["/api/days", { title: "Push B", movements: ["Bench Press", "Pushups"] }]);
});

test("brings back what was typed when another day is no longer copied", async () => {
  const pull = { ...push, id: "2", title: "Pull A", movements: ["Pullups"] };
  open("/days/new", signedIn, { "/api/days": () => Response.json([push, pull]) });
  await heading("Create a day template");
  type("Movement 1", "Flyes");

  type("Copy from another day", "1");
  type("Copy from another day", "2");
  expect(movements()).toEqual(["Pullups"]);
  type("Copy from another day", "");
  expect(movements()).toEqual(["Flyes"]);
});

test("only offers to copy when there is another day, and not while editing", async () => {
  open("/days/new", signedIn, { "/api/days": () => Response.json([]) });
  await heading("Create a day template");
  expect(screen.queryByLabelText("Copy from another day")).toBeNull();
  cleanup();

  open("/days/1/edit", signedIn);
  await heading("Edit Push A");
  expect(screen.queryByLabelText("Copy from another day")).toBeNull();
});

test.each(["/days/2/edit", "/days/2/delete"])("shows that %s doesn't exist", async (address) => {
  open(address, signedIn);

  await heading("Page not found");
});

test("asks before deleting a day template", async () => {
  open("/", signedIn, { "/api/days/1": (request) => request ? new Response(null, { status: 204 }) : Response.json(push) });
  fireEvent.click(await screen.findByRole("link", { name: "Delete Push A" }));
  await heading("Delete Push A?");
  expect(vi.mocked(fetch).mock.calls.some(([, request]) => request !== undefined)).toBe(false);

  press("Delete day template");
  await heading("Your workouts");
  expect(vi.mocked(fetch).mock.calls.filter(([, request]) => request?.method === "DELETE").map(([address]) => address)).toEqual(["/api/days/1"]);
});
