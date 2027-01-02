import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

const ada = { name: "Ada Lovelace", username: "ada" };
const main = { id: "primary", name: "Ada", isMain: true };
const family = { id: "family", name: "Family", isMain: false };
const listing = (status: string, calendars: object[] = [], chosenIds: string[] = ["primary"]) => () => Response.json({ status, calendars, chosenIds });

/** Opens the page for someone, whose connection is gone once the server answers a request to disconnect. */
function open(isConnected: boolean, {
  path = "/google", isAvailable = true, isConnectedAfter = false,
  disconnect = (): Response | Promise<Response> => Response.json({ isWithdrawn: true }),
  calendars = (): Response | Promise<Response> => listing("Connected", [main, family])(),
  choose = () => Response.json({}),
} = {}) {
  let isConnectedNow = isConnected;
  const fetch = vi.fn((address: string, options?: RequestInit) => {
    if (address === "/api/me") {
      return Promise.resolve(Response.json(ada));
    }

    if (address.startsWith("/api/workouts")) {
      return Promise.resolve(Response.json({ url: "https://workouts.test/", days: [] }));
    }

    if (address.startsWith("/api/google/events")) {
      return Promise.resolve(Response.json({ status: isConnectedNow ? "Connected" : "NotConnected", events: [], isIncomplete: false }));
    }

    if (address === "/api/google/calendars") {
      return Promise.resolve(options?.method === "PUT" ? choose() : calendars());
    }

    if (options?.method === "DELETE") {
      return Promise.resolve(disconnect()).then((answer) => {
        isConnectedNow = isConnectedAfter || !answer.ok;
        return answer;
      });
    }

    return Promise.resolve(Response.json({ isAvailable, isConnected: isConnectedNow }));
  });
  vi.stubGlobal("fetch", fetch);
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />);
  return () => fetch.mock.calls.filter(([, options]) => options?.method === "PUT").map(([, options]) => JSON.parse(options?.body as string) as unknown);
}

const connectButton = () => screen.findByRole("button", { name: "Connect Google Calendar" });
const pressDisconnect = async () => { fireEvent.click(await screen.findByRole("button", { name: "Disconnect Google Calendar" })); };

afterEach(() => { vi.unstubAllGlobals(); });

test("says what connecting does, and sends the person to Google", async () => {
  open(false);
  const form = (await connectButton()).closest("form");
  expect([form?.method, form?.getAttribute("action")]).toEqual(["post", "/google/connect"]);
  expect(screen.getByText("can't add, change or delete anything", { exact: false })).toBeTruthy();
  expect(screen.getByText("none of your events", { exact: false })).toBeTruthy();
  expect(screen.queryByRole("alert")).toBeNull();
  expect(document.title).toBe("Google Calendar - LifeSync Calendar");
});

test("says so when the person comes back without a connection", async () => {
  open(false, { path: "/google?failed" });
  const alert = await screen.findByRole("alert");
  expect(alert.textContent).toContain("isn't connected");
  expect(document.activeElement).toBe(alert);
  expect(document.title).toBe("Error: Google Calendar - LifeSync Calendar");
  expect(await connectButton()).toBeTruthy();
});

test("says so when Google can't be reached to connect again, until the person disconnects", async () => {
  open(true, { path: "/google?unreachable", calendars: () => new Response(null, { status: 502 }) });
  expect((await screen.findByRole("alert")).textContent).toContain("couldn't be reached");
  await pressDisconnect();
  await connectButton();
  expect(await screen.findByText("Google Calendar is disconnected.")).toBeTruthy();
  expect(screen.queryByRole("alert")).toBeNull();
});

test("lets someone whose access ended connect again, and says so when that fails", async () => {
  open(true, { path: "/google?failed", calendars: listing("Expired") });
  const form = (await screen.findByRole("button", { name: "Connect Google Calendar again" })).closest("form");
  expect([form?.method, form?.getAttribute("action")]).toEqual(["post", "/google/connect"]);
  expect(screen.getByRole("status").textContent).toContain("can no longer read");
  expect(screen.getByRole("alert").textContent).toContain("isn't connected");
  expect(screen.queryByRole("checkbox")).toBeNull();
  expect(screen.getByRole("button", { name: "Disconnect Google Calendar" })).toBeTruthy();
});

test.each(["failed", "unreachable"])("doesn't show an old failure to someone who is connected (%s)", async (failure) => {
  open(true, { path: `/google?${failure}` });
  await screen.findByText("Google Calendar is connected.");
  expect(screen.queryByRole("alert")).toBeNull();
  expect(document.title).toBe("Google Calendar - LifeSync Calendar");
});

test("offers nothing when the server has no settings for Google", async () => {
  open(false, { isAvailable: false });
  expect(await screen.findByText("isn't set up here yet", { exact: false })).toBeTruthy();
  expect(screen.queryByRole("button", { name: "Connect Google Calendar" })).toBeNull();
});

test("disconnects", async () => {
  open(true);
  await pressDisconnect();
  expect(await screen.findByText("Google Calendar is disconnected.")).toBeTruthy();
  expect(await connectButton()).toBeTruthy();
  expect(screen.queryByRole("link", { name: /Google Account/ })).toBeNull();
  expect(document.activeElement).toBe(screen.getByRole("heading", { level: 1 }));
});

test("says where to remove the access when Google didn't confirm it", async () => {
  open(true, { disconnect: () => Response.json({ isWithdrawn: false }) });
  await pressDisconnect();
  expect((await screen.findByRole("link", { name: /Google Account/ })).getAttribute("href")).toBe("https://myaccount.google.com/connections");
  expect(await connectButton()).toBeTruthy();
});

test("leaves the focus alone when the person went back to their week before Google answered", async () => {
  let answer: (response: Response) => void = () => undefined;
  open(true, { disconnect: () => new Promise<Response>((resolve) => { answer = resolve; }) });
  await pressDisconnect();
  fireEvent.click(screen.getByRole("link", { name: "Back to your week" }));
  await screen.findByRole("heading", { name: "Your week" });
  const link = screen.getByRole("link", { name: "Next week" });
  link.focus();
  await act(async () => {
    answer(Response.json({ isWithdrawn: true }));
    await new Promise((resolve) => { setTimeout(resolve, 20); });
  });
  expect(document.activeElement).toBe(link);
});

test("doesn't say that it is disconnected when another tab connected again", async () => {
  open(true, { disconnect: () => Response.json({ isWithdrawn: false }), isConnectedAfter: true });
  await pressDisconnect();
  await waitFor(() => { expect(document.activeElement).toBe(screen.getByRole("heading", { level: 1 })); });
  expect(screen.getByText("Google Calendar is connected.", { exact: false })).toBeTruthy();
  expect(screen.queryByText("Google Calendar is disconnected.")).toBeNull();
});

test("stays connected when the server can't disconnect", async () => {
  open(true, { disconnect: () => new Response(null, { status: 500 }) });
  await pressDisconnect();
  expect((await screen.findByRole("alert")).textContent).toContain("wasn't saved");
  expect(screen.getByRole("button", { name: "Disconnect Google Calendar" })).toBeTruthy();
});

test("saves which calendars show", async () => {
  const sent = open(true);
  const box = await screen.findByRole("checkbox", { name: "Family" });
  expect(screen.getByRole("group", { name: "Calendars to show in your week" }).contains(box)).toBe(true);
  expect(screen.getByRole<HTMLInputElement>("checkbox", { name: "Ada (your main calendar)" }).checked).toBe(true);
  const save = () => { fireEvent.click(screen.getByRole("button", { name: "Save calendars" })); };
  fireEvent.click(box);
  save();
  const message = await screen.findByText("Saved. Your week shows the events of these calendars.");
  expect(document.activeElement).toBe(message);

  fireEvent.click(box);
  expect(screen.queryByText(/^Saved/)).toBeNull();
  fireEvent.click(screen.getByRole("checkbox", { name: /^Ada/ }));
  save();
  expect(await screen.findByText("Saved. Your week shows no Google events.")).toBeTruthy();
  expect(sent()).toEqual([{ ids: ["primary", "family"], previousIds: ["primary"] }, { ids: [], previousIds: ["primary", "family"] }]);
});

test("refuses more than 20 calendars", async () => {
  const ids = Array.from({ length: 21 }, (_, number) => String(number));
  const sent = open(true, {
    calendars: listing("Connected", ids.map((id) => ({ ...family, id, name: `Calendar ${id}` })), ids),
  });
  const first = await screen.findByRole("checkbox", { name: "Calendar 0" });
  fireEvent.click(screen.getByRole("button", { name: "Save calendars" }));
  expect(screen.getByText("Choose at most 20 calendars. You chose 21.").id).toBe(first.getAttribute("aria-describedby"));
  expect(document.activeElement).toBe(first);
  expect(sent()).toEqual([]);
});

test("says when a chosen calendar is gone, and takes it out when the person saves", async () => {
  const sent = open(true, { calendars: listing("Connected", [main, { ...family, name: null }], ["primary", "gone"]) });
  expect(await screen.findByText("no longer in your list at Google", { exact: false })).toBeTruthy();
  expect(screen.getByRole<HTMLInputElement>("checkbox", { name: "No name" }).checked).toBe(false);
  fireEvent.click(screen.getByRole("button", { name: "Save calendars" }));
  await screen.findByText(/^Saved/);
  expect(screen.queryByText("no longer in your list at Google", { exact: false })).toBeNull();
  expect(sent()).toEqual([{ ids: ["primary"], previousIds: ["primary", "gone"] }]);
});

test("says so when connecting again fails, also when the calendars can't be loaded", async () => {
  open(true, { path: "/google?failed", calendars: () => new Response(null, { status: 502 }) });
  expect((await screen.findByRole("alert")).textContent).toContain("isn't connected");
});

test("keeps the choice when the server refuses it", async () => {
  open(true, { choose: () => Response.json({ errors: { calendars: ["Your calendars at Google have changed."] } }, { status: 400 }) });
  const box = await screen.findByRole<HTMLInputElement>("checkbox", { name: "Family" });
  fireEvent.click(box);
  fireEvent.click(screen.getByRole("button", { name: "Save calendars" }));
  expect((await screen.findByRole("alert")).textContent).toContain("Your calendars at Google have changed.");
  expect(box.checked).toBe(true);
});

test.each([
  ["Google doesn't answer", () => new Response(null, { status: 502 }), "can't be shown right now"],
  ["the person is signed out", () => new Response(null, { status: 401 }), "until you sign in again"],
  ["the server no longer has settings for Google", listing("NotAvailable"), "isn't set up here any more"],
  ["Google is slow", () => new Promise<Response>(() => undefined), "Loading your calendars"],
])("can still disconnect when %s", async (_, calendars, message) => {
  open(true, { calendars });
  expect(await screen.findByText(message, { exact: false })).toBeTruthy();
  await pressDisconnect();
  expect(await screen.findByText("Google Calendar is disconnected.")).toBeTruthy();
});

test("the week links to the page", async () => {
  open(false, { path: "/" });
  fireEvent.click(await screen.findByRole("link", { name: "Connect Google Calendar" }));
  expect(await connectButton()).toBeTruthy();
});
