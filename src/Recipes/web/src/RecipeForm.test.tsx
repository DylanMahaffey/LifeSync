import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { RecipeForm } from "./RecipeForm";

const server = vi.fn<(address: string, request: RequestInit) => Promise<Response>>();

beforeEach(async () => {
  server.mockResolvedValue(Response.json({ username: "ada", slug: "soup" }, { status: 201 }));
  vi.stubGlobal("fetch", server);
  const routes = [
    { id: "suggestions", loader: () => ({ tags: ["Baking", "French", "Savory"], ingredients: ["Chicken stock", "Eggs", "Stock"] }), children: [{ path: "/recipes/new", element: <RecipeForm heading="Add a recipe" /> }] },
    { path: "/recipes/ada/soup", element: <p>Saved</p> },
  ];
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: ["/recipes/new"] })} />);
  await screen.findByLabelText("Title");
});

afterEach(() => {
  server.mockReset();
  vi.unstubAllGlobals();
});

const type = (label: string, value: string) => { fireEvent.change(screen.getByLabelText(label), { target: { value } }); };
const press = (name: string) => { fireEvent.click(screen.getByRole("button", { name })); };
const ingredient = (number: number) => within(screen.getByRole("group", { name: `Ingredient ${String(number)}` }));
const sent = () => JSON.parse(server.mock.calls[0]?.[1].body as string) as unknown;

const fillInWhatIsNeeded = () => { type("Title", "Soup"); };

test("only shows what most recipes need until more is asked for", () => {
  press("Add an ingredient");
  press("More options for ingredient 2");

  expect(screen.queryByLabelText("Description (optional)")).toBeNull();
  for (const label of ["Amount type", "Optional"]) {
    expect(ingredient(1).queryByLabelText(label)).toBeNull();
    expect(ingredient(2).getByLabelText(label)).toBeTruthy();
  }
});

test("saves without tags, servings, ingredients or steps", async () => {
  fillInWhatIsNeeded();
  press("Save recipe");

  await screen.findByText("Saved");
  expect(sent()).toEqual({
    title: "Soup", description: null, tags: [], servings: null, macros: null, ingredients: [], steps: [],
  });
});

test("sends everything that is filled in, and leaves out empty rows", async () => {
  fillInWhatIsNeeded();
  press("Add a description");
  expect(document.activeElement).toBe(screen.getByLabelText("Description (optional)"));
  type("Description (optional)", "Warm");
  type("Tags (optional)", "Weeknight");
  fireEvent.keyDown(screen.getByLabelText("Tags (optional)"), { key: "Enter" });
  type("Tags (optional)", " french"); // Not added yet, but saved all the same.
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
    title: "Soup", description: "Warm", tags: ["Weeknight", "French"], servings: 4, macros: null,
    ingredients: [{ amount: 1.5, unit: "liter", amountText: null, toTaste: false, optional: false, name: "stock" }], steps: ["Heat."],
  });
});

test("sends amounts in words, to taste, and optional ingredients", async () => {
  fillInWhatIsNeeded();
  const fill = (number: number, label: string, value: string) => {
    fireEvent.change(ingredient(number).getByLabelText(label), { target: { value } });
  };
  fill(1, "Amount", "2"); // Typed before choosing "to taste", so it isn't sent.
  press("More options for ingredient 1");
  expect(document.activeElement).toBe(ingredient(1).getByLabelText("Amount type"));
  expect(ingredient(1).getByLabelText<HTMLInputElement>("Amount").value).toBe("2");
  fill(1, "Amount type", "toTaste");
  expect(ingredient(1).queryByLabelText("Amount")).toBeNull();
  fill(1, "Name", "salt");
  press("Add an ingredient");
  press("More options for ingredient 2");
  fill(2, "Amount type", "described");
  fill(2, "Amount in words", "a handful");
  fill(2, "Name", "basil");
  fireEvent.click(ingredient(2).getByLabelText("Optional"));
  press("Save recipe");

  await screen.findByText("Saved");
  expect(sent()).toMatchObject({
    ingredients: [
      { amount: null, unit: null, amountText: null, toTaste: true, optional: false, name: "salt" },
      { amount: null, unit: null, amountText: "a handful", toTaste: false, optional: true, name: "basil" },
    ],
  });
});

test("asks for macros only when they are wanted, and then for all of them", async () => {
  fillInWhatIsNeeded();
  expect(screen.queryByLabelText("Calories")).toBeNull();
  press("Add macros");
  expect(document.activeElement).toBe(screen.getByLabelText("Calories"));
  type("Calories", "320");
  type("Protein (g)", "12.5");
  type("Carbs (g)", "a lot");
  press("Save recipe");

  expect(document.activeElement).toBe(screen.getByLabelText("Servings"));
  expect(screen.getByText("Enter a whole number from 1 to 1000, or remove the macros.")).toBeTruthy();
  expect(screen.getAllByText("Enter a number from 0 to 1000, like 12 or 12.5.")).toHaveLength(2);
  expect(server).not.toHaveBeenCalled();

  type("Servings", "4");
  type("Carbs (g)", "40");
  type("Fat (g)", "0");
  press("Save recipe");
  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ servings: 4, macros: { calories: 320, protein: 12.5, carbs: 40, fat: 0 } });
});

test("can remove macros again", async () => {
  fillInWhatIsNeeded();
  press("Add macros");
  type("Calories", "320");
  press("Remove macros");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Add macros" }));
  press("Save recipe");

  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ servings: null, macros: null });
});

test("asks for the amount when it should be described", () => {
  fillInWhatIsNeeded();
  press("More options for ingredient 1");
  fireEvent.change(ingredient(1).getByLabelText("Amount type"), { target: { value: "described" } });
  fireEvent.change(ingredient(1).getByLabelText("Name"), { target: { value: "basil" } });
  press("Save recipe");

  expect(screen.getByText(/Describe the amount/)).toBeTruthy();
  expect(document.activeElement).toBe(ingredient(1).getByLabelText("Amount in words"));
  expect(server).not.toHaveBeenCalled();
});

test("says what is wrong, and moves to the first problem", () => {
  type("Servings (optional)", "a few");
  fireEvent.change(ingredient(1).getByLabelText("Amount"), { target: { value: "some" } });
  press("Save recipe");

  expect(document.activeElement).toBe(screen.getByLabelText("Title"));
  expect(document.title).toBe("Error: Add a recipe - LifeSync Recipes");
  expect(screen.getByText("Enter a title.")).toBeTruthy();
  expect(screen.getByText(/whole number from 1 to 1000/)).toBeTruthy();
  expect(screen.getByText(/Enter an amount like/)).toBeTruthy();
  expect(screen.getByText(/Enter what the ingredient is/)).toBeTruthy();
  expect(server).not.toHaveBeenCalled();
});

test("suggests ingredients while typing a name, and never insists", async () => {
  Element.prototype.scrollIntoView = vi.fn(); // The simulated browser doesn't have it.
  fillInWhatIsNeeded();
  const name = ingredient(1).getByRole<HTMLInputElement>("combobox", { name: "Name" });
  const suggested = () => [...(screen.queryByRole("listbox", { name: "Suggestions" })?.children ?? [])].map(({ textContent }) => textContent);
  const typeName = (value: string) => { fireEvent.change(name, { target: { value } }); };

  fireEvent.click(name);
  fireEvent.keyDown(name, { key: "ArrowDown" });
  expect(suggested()).toEqual([]); // Nothing is typed yet.
  typeName("STO");
  expect(suggested()).toEqual(["Chicken stock", "Stock"]);
  fireEvent.keyDown(name, { key: "ArrowDown" });
  expect(fireEvent.keyDown(name, { key: "Enter" })).toBe(false); // Picks, and doesn't send the form.
  expect([name.value, suggested()]).toEqual(["Chicken stock", []]);

  typeName("Stock");
  expect(suggested()).toEqual(["Chicken stock"]); // Not what is already there.
  typeName("egg");
  fireEvent.click(screen.getByRole("option", { name: "Eggs" }));
  expect(name.value).toBe("Eggs");

  typeName("egg wash");
  expect(fireEvent.keyDown(name, { key: "Enter" })).toBe(true); // Sends the form as usual.
  press("Save recipe");
  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ ingredients: [{ name: "egg wash" }] });
});

test("refuses more than 20 tags", () => {
  fillInWhatIsNeeded();
  const field = screen.getByLabelText("Tags (optional)");
  for (let number = 1; number <= 21; number++) {
    type("Tags (optional)", `tag ${String(number)}`);
    fireEvent.keyDown(field, { key: "Enter" });
  }

  press("Save recipe");
  expect(screen.getByText("Use 20 tags at most.")).toBeTruthy();
  expect(document.activeElement).toBe(field);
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
