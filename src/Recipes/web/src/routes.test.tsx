import { fireEvent, render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

/** Opens the app at an address, with a server that gives these answers. Recipes start out empty. */
function open(address: string, me: () => Response, answers: Record<string, (request?: RequestInit) => Response> = {}) {
  const all: typeof answers = { "/api/me": me, "/api/recipes": () => Response.json([]), ...answers };
  vi.stubGlobal("fetch", vi.fn((url: string, request?: RequestInit) => {
    const { pathname } = new URL(url, "https://recipes.test"); // Follows ".." like a browser does.
    return Promise.resolve(all[pathname]?.(request) ?? new Response(null, { status: 404 }));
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
  updatedAtUtc: "2026-12-24T12:00:00.123456Z",
};

test("lists recipes and opens one", async () => {
  open("/", signedIn, { "/api/recipes": () => Response.json([soup]), "/api/recipes/1": () => Response.json(soup) });

  fireEvent.click(await screen.findByRole("link", { name: "Soup" }));
  await heading("Soup");
  expect(document.title).toBe("Soup - LifeSync Recipes");
  expect(screen.getAllByRole("listitem").map((item) => item.textContent)).toEqual(["1/2 liter stock", "Heat."]);
  expect(screen.queryByText(/Serves/)).toBeNull();
});

test.each(["/recipes/2", "/recipes/2/edit", "/recipes/2/delete", "/recipes/..%2Fme"])("says when there is no recipe for %s", async (address) => {
  open(address, signedIn);

  await heading("Page not found");
});

const stew = {
  ...soup,
  title: "Stew",
  description: "Warm",
  cuisine: "french",
  servings: 4,
  ingredients: [
    ...soup.ingredients,
    { amount: null, unit: null, amountText: null, toTaste: true, optional: false, name: "salt" },
    { amount: null, unit: null, amountText: "a handful", toTaste: false, optional: true, name: "parsley" },
  ],
};

test.each([soup, stew])("opens $title for editing with everything filled in", async (recipe) => {
  let sent: { updatedAtUtc: string; recipe: object } | undefined;
  open("/recipes/1", signedIn, {
    "/api/recipes/1": (request) => {
      if (request?.method !== "PUT") {
        return Response.json(recipe);
      }

      sent = JSON.parse(request.body as string) as typeof sent;
      return new Response(null, { status: 204 });
    },
  });
  fireEvent.click(await screen.findByRole("link", { name: "Edit recipe" }));
  await heading(`Edit ${recipe.title}`);
  fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Broth" } });
  fireEvent.click(screen.getByRole("button", { name: "Save recipe" }));

  await heading(recipe.title); // The recipe's page again. This server still has the old title.
  expect({ id: "1", updatedAtUtc: sent?.updatedAtUtc, ...sent?.recipe }).toEqual({ ...recipe, title: "Broth" });
});

test.each([
  [409, "changed somewhere else"],
  [404, "has been deleted"],
])("keeps the changes when the server answers %i to an edit", async (status, message) => {
  open("/recipes/1/edit", signedIn, {
    "/api/recipes/1": (request) => (request?.method === "PUT" ? new Response(null, { status }) : Response.json(soup)),
  });
  await heading("Edit Soup");
  fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Broth" } });
  fireEvent.click(screen.getByRole("button", { name: "Save recipe" }));

  expect((await screen.findByRole("alert")).textContent).toContain(message);
  expect(screen.getByLabelText<HTMLInputElement>("Title").value).toBe("Broth");
});

test("leaves the recipe alone when editing is cancelled", async () => {
  open("/recipes/1/edit", signedIn, { "/api/recipes/1": () => Response.json(soup) });

  fireEvent.click(await screen.findByRole("link", { name: "Cancel" }));
  await heading("Soup");
  expect(vi.mocked(fetch).mock.calls.every(([, request]) => request === undefined)).toBe(true);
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

/** Opens the soup, chooses to delete it, and answers that request like this. */
async function deleteSoup(answer: () => Response) {
  open("/recipes/1", signedIn, { "/api/recipes/1": (request) => (request?.method === "DELETE" ? answer() : Response.json(soup)) });
  fireEvent.click(await screen.findByRole("link", { name: "Delete recipe" }));
  await heading("Delete Soup?");
  expect(vi.mocked(fetch).mock.calls.some(([, request]) => request?.method === "DELETE")).toBe(false);
  fireEvent.click(screen.getByRole("button", { name: "Delete recipe" }));
}

test.each([204, 404])("asks before deleting, then shows the dashboard when the server answers %i", async (status) => {
  await deleteSoup(() => new Response(null, { status }));

  await heading("Your recipes");
});

test.each([
  ["You've been signed out", () => new Response(null, { status: 401 })],
  ["wasn't deleted. Try again", () => new Response(null, { status: 500 })],
  ["can't be reached", () => { throw new TypeError("Failed to fetch"); }],
])("says %s when the recipe can't be deleted", async (message, answer) => {
  await deleteSoup(answer);

  const alert = await screen.findByRole("alert");
  expect(alert.textContent).toContain(message);
  expect(document.activeElement).toBe(alert);
  expect(screen.getByRole("button", { name: "Delete recipe" })).toHaveProperty("disabled", false);
});
