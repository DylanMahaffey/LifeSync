import { AppContext } from "@lifesync/shared/app";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { RecipeForm } from "./RecipeForm";
import { app } from "./routes";

const server = vi.fn<(address: string, request: RequestInit) => Promise<Response>>();

const macros = { calories: 100, protein: 1, carbs: 2, fat: 3 };
const foods = [
  { id: 1, name: "Wheat flour", ...macros, weights: { cup: 125 } },
  { id: 2, name: "Garlic, raw", ...macros, weights: { clove: 3, cup: 136 } },
  { id: 3, name: "Onions, raw", ...macros, weights: { small: 70, large: 150 } },
  { id: 4, name: "Salt, table", calories: 0, protein: 0, carbs: 0, fat: 0, weights: { tsp: 6 } },
];
/** What was calculated with before: 2 eggs weighed 100 g, and an onion without a name of its own 90 g. */
const plain = { amountText: null, toTaste: false, optional: false };
const label = { grams: 30, calories: 120, protein: 1.5, carbs: 1, fat: 12 };
const used = {
  ingredients: [
    { ...plain, name: "Eggs", amount: 2, unit: null, food: { id: 5, label: null, grams: 100 } },
    { ...plain, name: "Cream cheese", amount: 1, unit: "cup", food: { id: null, label, grams: 225 } },
    { ...plain, name: "Onions, raw", amount: 1, unit: null, food: { id: 3, label: null, grams: 90 } },
  ],
  foods: [{ id: 5, name: "Egg, whole, raw", ...macros, weights: { large: 50, small: 38 } }, ...foods.filter(({ id }) => id === 3)],
};
const recipes = [
  { id: "7", slug: "pizza-dough", title: "Pizza dough", servings: 4, hasMacros: true },
  { id: "8", slug: "pancakes", title: "Pancakes", servings: null, hasMacros: false },
  { id: "9", slug: "pancakes-2", title: "Pancakes", servings: 2, hasMacros: true },
];
const findFood = (search: string) => foods.filter(({ name }) => name.toLowerCase().includes(search.toLowerCase()));

beforeEach(async () => {
  server.mockImplementation((address) => Promise.resolve(address.startsWith("/api/foods?search=")
    ? Response.json(findFood(decodeURIComponent(address.split("=")[1] ?? "")))
    : Response.json({ username: "ada", slug: "soup" }, { status: 201 })));
  vi.stubGlobal("fetch", server);
  const routes = [
    { id: "suggestions", loader: () => ({ tags: ["Baking", "French", "Savory"], ingredients: ["Chicken stock", "Eggs", "Stock"], recipes, used }), children: [{ path: "/recipes/new", element: <RecipeForm heading="Add a recipe" /> }] },
    { path: "/recipes/ada/soup", element: <p>Saved</p> },
  ];
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: ["/recipes/new"] })} />, {
    wrapper: ({ children }) => <AppContext value={app}>{children}</AppContext>,
  });
  await screen.findByLabelText("Title");
});

afterEach(() => {
  server.mockReset();
  vi.unstubAllGlobals();
});

const type = (label: string, value: string) => { fireEvent.change(screen.getByLabelText(label), { target: { value } }); };
const press = (name: string) => { fireEvent.click(screen.getByRole("button", { name })); };
const ingredient = (number: number) => within(screen.getByRole("group", { name: `Ingredient ${String(number)}` }));
const saves = () => server.mock.calls.filter(([address]) => address === "/api/recipes");
const added = () => saves().map(([, request]) => JSON.parse(request.body as string) as { id: string; recipe: unknown });
const sent = () => added()[0]?.recipe;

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

test("keeps the ID of a recipe when it is saved again, so that it isn't added twice", async () => {
  server.mockRejectedValueOnce(new Error("The answer got lost."));
  type("Title", "Suop");
  press("Save recipe");
  await screen.findByRole("alert");
  type("Title", "Soup");
  press("Save recipe");

  await screen.findByText("Saved");
  const [first, again] = added();
  expect(again).toMatchObject({ id: first?.id, recipe: { title: "Soup" } });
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
    ingredients: [{ amount: 1.5, unit: "liter", amountText: null, toTaste: false, optional: false, name: "stock", food: null, linkedRecipeId: null }], steps: ["Heat."],
  });
});

test("sends amounts in words, to taste, and optional ingredients", async () => {
  fillInWhatIsNeeded();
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
  expect(document.activeElement).toBe(screen.getByLabelText("Where they come from"));
  type("Where they come from", "typed");
  expect(screen.queryByLabelText("Food")).toBeNull();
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
  type("Where they come from", "typed");
  type("Calories", "320");
  press("Remove macros");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Add macros" }));
  press("Save recipe");

  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ servings: null, macros: null });
});

/** Fills in a field of an ingredient. */
const fill = (number: number, label: string, value: string) => {
  fireEvent.change(ingredient(number).getByLabelText(label), { target: { value } });
};
const weight = (number: number) => ingredient(number).queryByLabelText<HTMLInputElement>("Total weight (g)")?.value;

/** Searches for a food from its field, and picks the only match. */
async function pickFood(number: number, label = "Food") {
  Element.prototype.scrollIntoView = vi.fn(); // The simulated browser doesn't have it.
  const field = ingredient(number).getByLabelText(label);
  fireEvent.focus(field);
  fireEvent.keyDown(field, { key: "ArrowDown" });
  await screen.findByRole("listbox", { name: "Suggestions" });
  fireEvent.keyDown(field, { key: "ArrowDown" });
  fireEvent.keyDown(field, { key: "Enter" });
  fireEvent.blur(field);
}

/** A recipe for 2 with one ingredient, whose macros will be calculated. */
function startCalculating(amount: string, unit: string, name: string) {
  fillInWhatIsNeeded();
  type("Servings (optional)", "2");
  fill(1, "Amount", amount);
  fill(1, "Unit", unit);
  fill(1, "Name", name);
  press("Add macros");
}

test("finds foods by the ingredient's name, and works out their weight", async () => {
  startCalculating("2", "cup", "flour");
  expect(weight(1)).toBeUndefined(); // It needs a food first.
  await pickFood(1);
  expect(ingredient(1).getByLabelText<HTMLInputElement>("Food").value).toBe("Wheat flour");
  expect(weight(1)).toBe("250");

  fill(1, "Amount", "1");
  expect(weight(1)).toBe("125");
  fill(1, "Total weight (g)", "130");
  fill(1, "Name", "white flour");
  expect(weight(1)).toBe("130"); // Only a new amount or food changes it.
  press("Save recipe");

  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ servings: 2, macros: null, ingredients: [{ name: "white flour", food: { id: 1, grams: 130 } }] });
});

test("uses the food as the name of an ingredient without one", async () => {
  startCalculating("2", "cup", "");
  const note = () => ingredient(1).queryByText("Also used as the ingredient's name.");
  fill(1, "Food", "unicorn");
  press("Save recipe");
  expect(ingredient(1).getByText("Pick a food from the suggestions, or copy from its label.")).toBeTruthy();
  expect(ingredient(1).queryByText("Enter what the ingredient is, or remove it.")).toBeNull();
  expect(note()).toBeNull();

  fill(1, "Food", "flour");
  await pickFood(1);
  expect(note()).toBeTruthy();
  fill(1, "Name", "My flour");
  expect(note()).toBeNull();
  fill(1, "Name", " ");
  press("Save recipe");
  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ ingredients: [{ name: "Wheat flour", food: { id: 1 } }] });
});

test("remembers the weight of an ingredient that is named after its food", async () => {
  startCalculating("2", "", "");
  fill(1, "Food", "onion");
  await pickFood(1);
  expect(weight(1)).toBe("180");
});

test("doesn't use the food as the name when the macros are typed in after all", async () => {
  startCalculating("2", "cup", "");
  fill(1, "Food", "flour");
  await pickFood(1);
  type("Where they come from", "typed");
  press("Save recipe");
  expect(ingredient(1).getByText("Enter what the ingredient is, or remove it.")).toBeTruthy();
});

test("still asks for the name of an ingredient with a label", () => {
  startCalculating("2", "cup", "");
  press("Copy from its label for ingredient 1");
  press("Save recipe");
  expect(ingredient(1).getByText("Enter what the ingredient is, or remove it.")).toBeTruthy();
});

test("asks for a weight that isn't clear, and never keeps an old one", async () => {
  startCalculating("1", "", "onions");
  await pickFood(1);
  expect(weight(1)).toBe("");
  expect(screen.getByText("One weighs, for example: small: 70 g; large: 150 g")).toBeTruthy();
  press("Save recipe");
  expect(screen.getByText("Enter the weight in grams, like 150 or 12.5.")).toBeTruthy();
  expect(document.activeElement).toBe(ingredient(1).getByLabelText("Total weight (g)"));

  fill(1, "Total weight (g)", "150");
  fill(1, "Amount", "2");
  expect(weight(1)).toBe("");
  expect(saves()).toHaveLength(0);
});

test("needs no weight for salt, and nothing for an optional ingredient", async () => {
  startCalculating("", "", "salt");
  press("More options for ingredient 1");
  fill(1, "Amount type", "toTaste");
  await pickFood(1);
  expect(weight(1)).toBeUndefined();
  press("Add an ingredient");
  press("More options for ingredient 2");
  fireEvent.click(ingredient(2).getByLabelText("Optional"));
  fill(2, "Name", "basil");
  expect(ingredient(2).getByLabelText("Food (optional)")).toBeTruthy();
  press("Save recipe");

  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ ingredients: [{ name: "salt", food: { id: 4, grams: null } }, { name: "basil", food: null }] });
});

test("takes the macros of a food that isn't in the data from its label", async () => {
  startCalculating("8", "ounce", "mascarpone");
  press("Copy from its label for ingredient 1");
  expect(document.activeElement).toBe(ingredient(1).getByLabelText("Serving size (g)"));
  expect(ingredient(1).queryByLabelText("Food")).toBeNull();
  expect(weight(1)).toBe("226.8");
  press("Save recipe");
  expect(screen.getByText("Enter what a serving weighs in grams, like 30.")).toBeTruthy();
  expect(screen.getAllByText("Enter a number from 0 to 1000, like 12 or 12.5.")).toHaveLength(3);
  expect(saves()).toHaveLength(0);

  for (const [label, value] of [["Serving size (g)", "30"], ["Calories", "120"], ["Protein (g)", "1.5"], ["Carbs (g)", "1"], ["Fat (g)", "12"]] as const) {
    fill(1, label, value);
  }

  press("Save recipe");
  await screen.findByText("Saved");
  expect(sent()).toMatchObject({
    macros: null,
    ingredients: [{ food: { id: null, label: { grams: 30, calories: 120, protein: 1.5, carbs: 1, fat: 12 }, grams: 226.8 } }],
  });
});

test("can search for a food again instead of using a label", async () => {
  startCalculating("1", "cup", "flour");
  press("Copy from its label for ingredient 1");
  expect(weight(1)).toBe(""); // A label doesn't say what a cup weighs.
  press("Search for a food for ingredient 1");
  expect(document.activeElement).toBe(ingredient(1).getByLabelText("Food"));
  await pickFood(1);
  expect(weight(1)).toBe("125");
  expect(screen.queryByRole("button", { name: /^Copy from its label/ })).toBeNull();
});

test("remembers the food and the weight of an ingredient", async () => {
  startCalculating("3", "", "eggs"); // Named before the macros were added.
  const food = () => ingredient(1).getByLabelText<HTMLInputElement>("Food");
  expect([food().value, weight(1)]).toEqual(["Egg, whole, raw", "150"]);
  expect(screen.getByText("Filled in from your other recipes.")).toBeTruthy();
  fill(1, "Unit", "pound");
  expect(weight(1)).toBe("1360.8"); // A pound is a pound.
  fill(1, "Unit", "cup");
  expect(weight(1)).toBe("");

  fill(1, "Name", "eggplant");
  expect(food().value).toBe(""); // It isn't an egg after all.
  fill(1, "Name", "cream cheese");
  fill(1, "Amount", "2");
  expect(screen.getByRole("group", { name: "One serving, from the label in your other recipes" })).toBeTruthy();
  expect(ingredient(1).getByLabelText<HTMLInputElement>("Serving size (g)").value).toBe("30");
  expect(weight(1)).toBe("450");
  press("Save recipe");
  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ ingredients: [{ name: "cream cheese", food: { id: null, label, grams: 450 } }] });
});

test("never replaces a food that someone picked", async () => {
  startCalculating("1", "cup", "flour");
  await pickFood(1);
  fill(1, "Name", "eggs");
  expect(ingredient(1).getByLabelText<HTMLInputElement>("Food").value).toBe("Wheat flour");
});

test("only accepts a food that was picked", async () => {
  startCalculating("1", "cup", "flour");
  const field = ingredient(1).getByLabelText("Food");
  fireEvent.focus(field);
  fill(1, "Food", "unicorn");
  await screen.findByText("No foods found. Try other words, or copy from its label.");
  press("Save recipe");
  expect(screen.getByText("Pick a food from the suggestions, or copy from its label.")).toBeTruthy();
  expect(document.activeElement).toBe(field);

  fill(1, "Food", ""); // Shows the foods for the name again.
  await pickFood(1);
  expect(weight(1)).toBe("125");
  fill(1, "Food", "Wheat flou");
  expect(weight(1)).toBeUndefined();
});

test("says so when the foods can't be loaded", async () => {
  startCalculating("1", "cup", "flour");
  server.mockRejectedValue(new TypeError("Failed to fetch"));
  fireEvent.focus(ingredient(1).getByLabelText("Food"));
  expect(await screen.findByText("The foods can't be loaded. Try again in a moment.")).toBeTruthy();
});

test("can't calculate without an ingredient that counts", () => {
  startCalculating("", "", "");
  press("Save recipe");
  expect(document.activeElement).toBe(screen.getByLabelText("Where they come from"));
  expect(screen.getByText(/Add an ingredient that isn't optional/)).toBeTruthy();
  expect(saves()).toHaveLength(0);
});

test.each([
  ["the reasons", JSON.stringify({ errors: { "Recipe.Ingredients": ["This is too high."], Tags: ["This is too long."] } }), "The recipe wasn't saved. This is too high. This is too long."],
  ["no reasons", "{}", "The recipe wasn't saved. Try again in a moment."],
  ["something else", "<p>Bad request</p>", "The recipe wasn't saved. Try again in a moment."],
])("shows why the server refuses a recipe when it answers with %s", async (_, answer, message) => {
  server.mockResolvedValue(new Response(answer, { status: 400 }));
  fillInWhatIsNeeded();
  press("Save recipe");
  expect((await screen.findByRole("alert")).textContent).toBe(message);
});

test("sends no foods when the macros are typed in after all", async () => {
  startCalculating("1", "cup", "flour");
  await pickFood(1);
  type("Where they come from", "typed");
  for (const label of ["Calories", "Protein (g)", "Carbs (g)", "Fat (g)"]) {
    type(label, "10");
  }

  press("Save recipe");
  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ macros: { calories: 10 }, ingredients: [{ food: null }] });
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

const suggested = () => [...(screen.queryByRole("listbox", { name: "Suggestions" })?.children ?? [])].map(({ textContent }) => textContent);

test("suggests ingredients while typing a name, and never insists", async () => {
  Element.prototype.scrollIntoView = vi.fn(); // The simulated browser doesn't have it.
  fillInWhatIsNeeded();
  const name = ingredient(1).getByRole<HTMLInputElement>("combobox", { name: "Name" });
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

test("links to a recipe only when it is picked", async () => {
  fillInWhatIsNeeded();
  const name = ingredient(1).getByLabelText<HTMLInputElement>("Name");
  const link = () => ingredient(1).queryByText(/^Links to/)?.textContent;
  fill(1, "Name", "Pizza dough");
  expect([link(), suggested()]).toEqual([undefined, ["Pizza dough (your recipe)"]]);

  fireEvent.click(screen.getByRole("option", { name: "Pizza dough (your recipe)" }));
  expect([name.value, link(), suggested()]).toEqual(["Pizza dough", "Links to your recipe Pizza dough", []]);
  fill(1, "Name", "thin pizza dough"); // Other words for the same recipe.
  expect(link()).toBe("Links to your recipe Pizza dough");

  press("Remove link from ingredient 1");
  expect([name.value, link()]).toEqual(["thin pizza dough", undefined]);
  expect(document.activeElement).toBe(name);

  fill(1, "Name", "pizza");
  fireEvent.click(screen.getByRole("option", { name: "Pizza dough (your recipe)" }));
  fill(1, "Name", "pizza"); // It doesn't suggest what it already links to.
  expect(suggested()).toEqual([]);
  press("Add an ingredient");
  fill(2, "Name", "Pizza dough");
  press("Save recipe");
  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ ingredients: [{ name: "pizza", linkedRecipeId: "7" }, { name: "Pizza dough", linkedRecipeId: null }] });
});

test("asks for servings of a linked recipe, and works them out when that is clear", async () => {
  startCalculating("1/2", "", "pizza");
  fill(1, "Name", "pizza dough");
  fireEvent.click(screen.getByRole("option", { name: "Pizza dough (your recipe)" }));
  const servings = () => ingredient(1).getByLabelText<HTMLInputElement>("Servings of Pizza dough");
  expect(ingredient(1).queryByLabelText("Food")).toBeNull();
  expect(screen.getByText("The whole recipe serves 4.")).toBeTruthy();
  expect(servings().value).toBe("2");
  fill(1, "Amount", "1/3");
  expect(servings().value).toBe("1 1/3");
  fill(1, "Unit", "gram");
  expect(servings().value).toBe(""); // Nobody knows what a serving weighs.
  press("Save recipe");
  expect(screen.getByText("Enter a number of servings like 2, 1.5 or 1/2.")).toBeTruthy();
  expect(document.activeElement).toBe(servings());

  fill(1, "Servings of Pizza dough", "1 1/2");
  fill(1, "Name", "my dough");
  expect(servings().value).toBe("1 1/2"); // Only another amount or recipe changes it.
  press("Save recipe");
  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ macros: null, ingredients: [{ name: "my dough", linkedRecipeId: "7", food: { id: null, label: null, grams: null, servings: 1.5 } }] });
});

test("says when a linked recipe has no macros, and lets an optional one go without servings", async () => {
  startCalculating("1", "cup", "flour");
  await pickFood(1);
  press("Add an ingredient");
  press("More options for ingredient 2");
  fireEvent.click(ingredient(2).getByLabelText("Optional"));
  fill(2, "Name", "pancakes");
  fireEvent.click(screen.getByRole("option", { name: "Pancakes (your recipe, pancakes)" }));
  expect(ingredient(2).getByText(/^That recipe has no macros yet/)).toBeTruthy();
  expect(ingredient(2).getByLabelText<HTMLInputElement>("Servings of Pancakes (optional)").value).toBe("");
  press("Remove link from ingredient 2");
  expect(ingredient(2).getByLabelText("Food (optional)")).toBeTruthy();
  fill(2, "Name", "pancake");
  fireEvent.click(screen.getByRole("option", { name: "Pancakes (your recipe, pancakes)" }));
  press("Save recipe");
  await screen.findByText("Saved");
  expect(sent()).toMatchObject({ ingredients: [{ food: { id: 1, servings: null } }, { linkedRecipeId: "8", food: null }] });
});

test("tells recipes with the same title apart, and forgets a link with its name", () => {
  fill(1, "Name", "pancake");
  expect(suggested()).toEqual(["Pancakes (your recipe, pancakes-2)", "Pancakes (your recipe, pancakes)"]);
  fireEvent.click(screen.getByRole("option", { name: "Pancakes (your recipe, pancakes-2)" }));
  expect(ingredient(1).getByText("Links to your recipe Pancakes")).toBeTruthy();
  fill(1, "Name", "eggs");
  fill(1, "Name", "egg");
  fireEvent.click(screen.getByRole("option", { name: "Eggs" })); // Another ingredient altogether.
  expect(ingredient(1).queryByText(/^Links to/)).toBeNull();

  fill(1, "Name", "pizza");
  fireEvent.click(screen.getByRole("option", { name: "Pizza dough (your recipe)" }));
  fill(1, "Name", "");
  expect(ingredient(1).queryByText(/^Links to/)).toBeNull();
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
