import { fireEvent, render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

function open(address: string, answer: Response) {
  vi.stubGlobal("fetch", vi.fn().mockResolvedValue(answer));
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [address] })} />);
}

const signedOut = () => Response.json({ name: null });
const signedIn = () => Response.json({ name: "Ada Lovelace" });
const heading = (name: string) => screen.findByRole("heading", { level: 1, name });

afterEach(() => {
  vi.unstubAllGlobals();
});

test("asks someone who isn't signed in to sign in or create an account", async () => {
  open("/", signedOut());

  expect((await screen.findByRole("link", { name: "Sign in" })).getAttribute("href")).toBe("/sign-in");
  expect(screen.getByRole("link", { name: "Create an account" }).getAttribute("href")).toBe("/create-account");
  expect(screen.queryByRole("button", { name: "Sign out" })).toBeNull();
  expect(document.title).toBe("LifeSync Recipes");
});

test("shows someone who is signed in their dashboard and lets them sign out", async () => {
  open("/", signedIn());

  await heading("Your recipes");
  expect(screen.getByText("You don't have any recipes yet.")).toBeTruthy();
  expect(screen.getByText("Ada Lovelace")).toBeTruthy();
  expect(screen.getByRole("button", { name: "Sign out" })).toBeTruthy();
  expect(screen.queryByRole("link", { name: "Sign in" })).toBeNull();
  expect(document.title).toBe("Your recipes - LifeSync Recipes");
});

test("says when a page doesn't exist", async () => {
  open("/no-such-page", signedOut());

  await heading("Page not found");
  expect(document.title).toBe("Page not found - LifeSync Recipes");
});

test("moves focus to the new page's heading, but not when the app opens", async () => {
  open("/no-such-page", signedIn());
  await heading("Page not found");
  expect(document.activeElement).toBe(document.body);

  fireEvent.click(screen.getByRole("link", { name: "go to the start page" }));
  expect(document.activeElement).toBe(await heading("Your recipes"));
});

test("says so when the server can't answer", async () => {
  vi.spyOn(console, "error").mockReturnValue(); // React Router also logs the failure.
  open("/", new Response(null, { status: 500 }));

  await heading("Something went wrong");
  expect(screen.getByRole("alert").textContent).toContain("Reload the page");
});
