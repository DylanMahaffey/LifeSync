import { render, screen, within } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import { App } from "./App";

function serverAnswers(response: Response) {
  vi.stubGlobal("fetch", vi.fn().mockResolvedValue(response));
}

afterEach(() => {
  vi.unstubAllGlobals();
});

test("asks someone who isn't signed in to sign in or create an account", async () => {
  serverAnswers(Response.json({ name: null }));
  render(<App />);

  expect((await screen.findByRole("link", { name: "Sign in" })).getAttribute("href")).toBe("/sign-in");
  expect(screen.getByRole("link", { name: "Create an account" }).getAttribute("href")).toBe("/create-account");
  expect(screen.queryByRole("button", { name: "Sign out" })).toBeNull();
});

test("greets someone who is signed in and lets them sign out", async () => {
  serverAnswers(Response.json({ name: "Ada Lovelace" }));
  render(<App />);

  expect(await screen.findByRole("heading", { name: "Hello, Ada Lovelace" })).toBeTruthy();
  expect(screen.getByRole("button", { name: "Sign out" })).toBeTruthy();
  expect(screen.queryByRole("link", { name: "Sign in" })).toBeNull();
});

test("says so when the server can't answer", async () => {
  serverAnswers(new Response(null, { status: 500 }));
  render(<App />);

  const alert = await screen.findByRole("alert");
  expect(within(alert).getByRole("heading", { level: 1 }).textContent).toBe("Something went wrong");
});
