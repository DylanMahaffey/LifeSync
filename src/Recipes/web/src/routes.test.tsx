import { fireEvent, render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

/** Opens the app at an address, with a server that gives these answers. Recipes start out empty. */
function open(address: string, me: () => Response, answers: Record<string, () => Response> = {}) {
  const all: Record<string, () => Response> = { "/api/me": me, "/api/recipes": () => Response.json([]), ...answers };
  vi.stubGlobal("fetch", vi.fn((url: string) => {
    const { pathname } = new URL(url, "https://recipes.test"); // Follows ".." like a browser does.
    return Promise.resolve(all[pathname]?.() ?? new Response(null, { status: 404 }));
  }));
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [address] })} />);
}

const signedOut = () => Response.json({ name: null });
const signedIn = () => Response.json({ name: "Ada Lovelace" });
const heading = (name: string) => screen.findByRole("heading", { level: 1, name });

afterEach(() => {
  vi.unstubAllGlobals();
});

test("asks someone who isn't signed in to sign in or create an account", async () => {
  open("/", signedOut);

  expect((await screen.findByRole("link", { name: "Sign in" })).getAttribute("href")).toBe("/sign-in");
  expect(screen.getByRole("link", { name: "Create an account" }).getAttribute("href")).toBe("/create-account");
  expect(screen.queryByRole("button", { name: "Sign out" })).toBeNull();
  expect(document.title).toBe("LifeSync Recipes");
});

test("shows someone who is signed in their dashboard and lets them sign out", async () => {
  open("/", signedIn);

  await heading("Your recipes");
  expect(screen.getByText("You don't have any recipes yet.")).toBeTruthy();
  expect(screen.getByText("Ada Lovelace")).toBeTruthy();
  expect(screen.getByRole("button", { name: "Sign out" })).toBeTruthy();
  expect(screen.queryByRole("link", { name: "Sign in" })).toBeNull();
  expect(document.title).toBe("Your recipes - LifeSync Recipes");
});

test("says when a page doesn't exist", async () => {
  open("/no-such-page", signedOut);

  await heading("Page not found");
  expect(document.title).toBe("Page not found - LifeSync Recipes");
});

test("moves focus to the new page's heading, but not when the app opens", async () => {
  open("/no-such-page", signedIn);
  await heading("Page not found");
  expect(document.activeElement).toBe(document.body);

  fireEvent.click(screen.getByRole("link", { name: "go to the start page" }));
  const newHeading = await heading("Your recipes");
  expect(document.activeElement).toBe(newHeading);
});

test("says so when the server can't answer", async () => {
  vi.spyOn(console, "error").mockReturnValue(); // React Router also logs the failure.
  open("/", () => new Response(null, { status: 500 }));

  await heading("Something went wrong");
  expect(screen.getByRole("alert").textContent).toContain("Reload the page");
});

const soup = {
  id: "1",
  title: "Soup",
  description: null,
  taste: "savory",
  method: "cooking",
  cuisine: null,
  servings: null,
  ingredients: [{ amount: 0.5, unit: "liter", amountText: null, toTaste: false, optional: false, name: "stock" }],
  steps: ["Heat."],
};

test("lists recipes and opens one", async () => {
  open("/", signedIn, { "/api/recipes": () => Response.json([soup]), "/api/recipes/1": () => Response.json(soup) });

  fireEvent.click(await screen.findByRole("link", { name: "Soup" }));
  await heading("Soup");
  expect(document.title).toBe("Soup - LifeSync Recipes");
  expect(screen.getAllByRole("listitem").map((item) => item.textContent)).toEqual(["1/2 liter stock", "Heat."]);
  expect(screen.queryByText(/Serves/)).toBeNull();
});

test.each(["/recipes/2", "/recipes/..%2Fme"])("says when there is no recipe at %s", async (address) => {
  open(address, signedIn);

  await heading("Page not found");
});

test("asks someone who isn't signed in to sign in before adding a recipe", async () => {
  open("/recipes/new", signedOut);

  expect(await screen.findByRole("link", { name: "Sign in" })).toBeTruthy();
  expect(screen.queryByRole("button", { name: "Save recipe" })).toBeNull();
});

test("notices when someone has signed out in another tab", async () => {
  let me: () => Response = signedIn;
  open("/", () => me());
  const add = await screen.findByRole("link", { name: "Add a recipe" });

  me = signedOut;
  fireEvent.click(add);
  expect(await screen.findByRole("link", { name: "Sign in" })).toBeTruthy();
  expect(screen.queryByText("Ada Lovelace")).toBeNull();
});
