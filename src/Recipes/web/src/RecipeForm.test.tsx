import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { RecipeForm } from "./RecipeForm";

const server = vi.fn<(address: string, request: RequestInit) => Promise<Response>>();

beforeEach(() => {
  server.mockResolvedValue(Response.json({ id: "1" }, { status: 201 }));
  vi.stubGlobal("fetch", server);
  const routes = [
    { path: "/recipes/new", element: <RecipeForm heading="Add a recipe" /> },
    { path: "/recipes/:id", element: <p>Saved</p> },
  ];
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: ["/recipes/new"] })} />);
});

afterEach(() => {
  server.mockReset();
  vi.unstubAllGlobals();
});

const type = (label: string, value: string) => { fireEvent.change(screen.getByLabelText(label), { target: { value } }); };
const press = (name: string) => { fireEvent.click(screen.getByRole("button", { name })); };
const ingredient = (number: number) => within(screen.getByRole("group", { name: `Ingredient ${String(number)}` }));
const sent = () => JSON.parse(server.mock.calls[0]?.[1].body as string) as unknown;

function fillInWhatIsNeeded() {
  type("Title", "Soup");
  type("Sweet or savory", "savory");
  type("Cooking or baking", "cooking");
}

test("saves without servings, a cuisine, ingredients or steps", async () => {
  fillInWhatIsNeeded();
  press("Save recipe");

  await screen.findByText("Saved");
  expect(sent()).toEqual({
    title: "Soup", description: null, taste: "savory", method: "cooking", cuisine: null, servings: null, ingredients: [], steps: [],
  });
});

test("sends everything that is filled in, and leaves out empty rows", async () => {
  fillInWhatIsNeeded();
  type("Description (optional)", "Warm");
  type("Cuisine (optional)", "french");
  type("Servings (optional)", "4");
  fireEvent.change(ingredient(1).getByLabelText("Amount"), { target: { value: "1 1/2" } });
  fireEvent.change(ingredient(1).getByLabelText("Unit"), { target: { value: "liter" } });
  fireEvent.change(ingredient(1).getByLabelText("Name"), { target: { value: "stock" } });
  press("Add an ingredient");
  type("Step 1", "Heat.");
  press("Add a step");
  press("Save recipe");

  await screen.findByText("Saved");
  expect(sent()).toEqual({
    title: "Soup", description: "Warm", taste: "savory", method: "cooking", cuisine: "french", servings: 4,
    ingredients: [{ amount: 1.5, unit: "liter", name: "stock" }], steps: ["Heat."],
  });
});

test("says what is wrong, and moves to the first problem", () => {
  type("Servings (optional)", "a few");
  fireEvent.change(ingredient(1).getByLabelText("Amount"), { target: { value: "some" } });
  press("Save recipe");

  expect(document.activeElement).toBe(screen.getByLabelText("Title"));
  expect(document.title).toBe("Error: Add a recipe - LifeSync Recipes");
  for (const message of ["Enter a title.", "Choose sweet, savory or both.", "Choose cooking, baking or both."]) {
    expect(screen.getByText(message)).toBeTruthy();
  }

  expect(screen.getByText(/whole number from 1 to 1000/)).toBeTruthy();
  expect(screen.getByText(/Enter an amount like/)).toBeTruthy();
  expect(screen.getByText(/Enter what the ingredient is/)).toBeTruthy();
  expect(server).not.toHaveBeenCalled();
});

test("adds and removes rows, and keeps focus where the person goes on", () => {
  fireEvent.change(ingredient(1).getByLabelText("Name"), { target: { value: "stock" } });
  press("Add an ingredient");
  expect(document.activeElement).toBe(ingredient(2).getByLabelText("Amount"));
  fireEvent.change(ingredient(2).getByLabelText("Name"), { target: { value: "salt" } });

  press("Remove ingredient 1");
  expect(ingredient(1).getByLabelText<HTMLInputElement>("Name").value).toBe("salt");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Add an ingredient" }));

  press("Remove step 1");
  expect(screen.queryByLabelText("Step 1")).toBeNull();
  press("Add a step");
  expect(document.activeElement).toBe(screen.getByLabelText("Step 1"));
});

test.each([
  [401, "You've been signed out"],
  [500, "The recipe wasn't saved"],
])("keeps what was typed when the server answers %i", async (status, message) => {
  server.mockResolvedValue(new Response(null, { status }));
  fillInWhatIsNeeded();
  press("Save recipe");

  const alert = await screen.findByRole("alert");
  expect(alert.textContent).toContain(message);
  expect(document.activeElement).toBe(alert);
  expect(screen.getByLabelText<HTMLInputElement>("Title").value).toBe("Soup");
  expect(screen.getByRole("button", { name: "Save recipe" })).toHaveProperty("disabled", false);
});

test("keeps what was typed when the server can't be reached", async () => {
  server.mockRejectedValue(new TypeError("Failed to fetch"));
  fillInWhatIsNeeded();
  press("Save recipe");

  await waitFor(() => { expect(screen.getByRole("alert").textContent).toContain("can't be reached"); });
  expect(screen.getByLabelText<HTMLInputElement>("Title").value).toBe("Soup");
});
