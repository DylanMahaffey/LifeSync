import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

const ada = { name: "Ada Lovelace", username: "ada" };

/** Opens the page for someone, whose connection is gone once the server answers a request to disconnect. */
function open(isConnected: boolean, {
  path = "/google", isAvailable = true, isConnectedAfter = false,
  disconnect = (): Response | Promise<Response> => Response.json({ isWithdrawn: true }),
} = {}) {
  let isConnectedNow = isConnected;
  vi.stubGlobal("fetch", vi.fn((address: string, options?: RequestInit) => {
    if (address === "/api/me") {
      return Promise.resolve(Response.json(ada));
    }

    if (address.startsWith("/api/workouts")) {
      return Promise.resolve(Response.json({ url: "https://workouts.test/", days: [] }));
    }

    if (address.startsWith("/api/google/events")) {
      return Promise.resolve(Response.json({ status: isConnectedNow ? "Connected" : "NotConnected", events: [] }));
    }

    if (options?.method === "DELETE") {
      return Promise.resolve(disconnect()).then((answer) => {
        isConnectedNow = isConnectedAfter || !answer.ok;
        return answer;
      });
    }

    return Promise.resolve(Response.json({ isAvailable, isConnected: isConnectedNow }));
  }));
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />);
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
  open(true, { path: "/google?unreachable" });
  expect((await screen.findByRole("alert")).textContent).toContain("can't be reached");
  await pressDisconnect();
  await connectButton();
  expect(await screen.findByText("Google Calendar is disconnected.")).toBeTruthy();
  expect(screen.queryByRole("alert")).toBeNull();
});

test("doesn't show an old failure to someone who is connected", async () => {
  open(true, { path: "/google?failed" });
  await screen.findByRole("button", { name: "Disconnect Google Calendar" });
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

test("the week links to the page", async () => {
  open(false, { path: "/" });
  fireEvent.click(await screen.findByRole("link", { name: "Connect Google Calendar" }));
  expect(await connectButton()).toBeTruthy();
});
