import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { routes } from "./routes";

/** Opens the app at an address, with a server that gives these answers. Recipes start out empty. */
function open(address: string, me: () => Response, answers: Record<string, (request?: RequestInit) => Response> = {}) {
  const all: typeof answers = { "/api/me": me, "/api/recipes/ada": () => Response.json([]), ...answers };
  vi.stubGlobal("fetch", vi.fn((url: string, request?: RequestInit) => {
    const { pathname } = new URL(url, "https://recipes.test"); // Follows ".." like a browser does.
    return Promise.resolve(all[pathname]?.(request) ?? new Response(null, { status: 404 }));
  }));
  const router = createMemoryRouter(routes, { initialEntries: [address] });
  render(<RouterProvider router={router} />);
  return router;
}

const signedOut = () => Response.json({ name: null, username: null });
const signedIn = () => Response.json({ name: "Ada Lovelace", username: "ada" });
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
  const router = open("/", signedIn);

  await heading("Your recipes");
  expect(router.state.location.pathname).toBe("/recipes/ada");
  expect(document.activeElement).toBe(document.body); // The app only just opened.
  expect(screen.getByText("You don't have any recipes yet.")).toBeTruthy();
  expect(screen.queryByRole("search")).toBeNull();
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
  username: "ada",
  slug: "soup",
  title: "Soup",
  description: null,
  tags: ["Savory", "Weeknight"],
  servings: null,
  macros: null,
  macrosWithOptional: [],
  macrosProblem: null,
  foods: [],
  linkedRecipes: [],
  usedIn: [],
  ingredients: [{ amount: 0.5, unit: "liter", amountText: null, toTaste: false, optional: false, name: "stock", food: null, linkedRecipeId: null }],
  steps: ["Heat."],
  updatedAtUtc: "2026-12-24T12:00:00.123456Z",
};

/** The same recipe as the list has it. */
const listed = { id: "1", username: "ada", slug: "soup", title: "Soup", tags: ["Savory", "Weeknight"], ingredientNames: ["stock"] };

test("lists recipes and opens one", async () => {
  open("/", signedIn, { "/api/recipes/ada": () => Response.json([listed]), "/api/recipes/ada/soup": () => Response.json(soup) });

  fireEvent.click(await screen.findByRole("link", { name: "Soup" }));
  await heading("Soup");
  expect(document.title).toBe("Soup - LifeSync Recipes");
  expect(screen.getAllByRole("listitem").map((item) => item.textContent)).toEqual(["1/2 liter stock", "Heat."]);
  expect(screen.queryByText(/Serves/)).toBeNull();
});

/** Opens a list with a soup and a cake. */
function openList(address: string) {
  const cake = { ...listed, id: "2", slug: "cake", title: "Cake", tags: ["Sweet"], ingredientNames: ["flour"] };
  return open(address, signedIn, {
    "/api/recipes/ada": () => Response.json([listed, cake]),
    "/api/recipes/ada/soup": () => Response.json(soup),
  });
}

const results = () => screen.queryAllByRole("listitem").map((item) => item.querySelector("h2")?.textContent);
const says = async (text: string) => { await waitFor(() => { expect(screen.getByRole("status").textContent).toBe(text); }); };
const fieldValue = (label: string) => screen.getByLabelText<HTMLInputElement>(label).value;

test("searches by title and ingredient, and clears the search", async () => {
  const router = openList("/recipes/ada");
  await heading("Your recipes");
  await says("2 recipes");

  fireEvent.change(screen.getByLabelText("Ingredient"), { target: { value: "stock " } });
  expect(results()).toEqual(["Soup", "Cake"]); // Nothing changes before the search.
  fireEvent.click(screen.getByRole("button", { name: "Search" }));
  await says("Showing 1 of 2 recipes");
  expect(results()).toEqual(["Soup"]);
  expect(router.state.location.search).toBe("?ingredient=stock");

  fireEvent.change(screen.getByLabelText("Title"), { target: { value: "cake" } });
  fireEvent.click(screen.getByRole("button", { name: "Search" }));
  await says("No recipes match your search.");
  expect(results()).toEqual([]);

  fireEvent.click(screen.getByRole("button", { name: "Clear" }));
  await says("2 recipes");
  expect(router.state.location.search).toBe("");
  expect([fieldValue("Title"), fieldValue("Ingredient")]).toEqual(["", ""]);
});

test("still shows a search after opening a recipe and going back", async () => {
  const router = openList("/recipes/ada?tag=Savory&title=soup");
  fireEvent.click(await screen.findByRole("link", { name: "Soup" }));
  await heading("Soup");

  await act(() => router.navigate(-1));
  await says("Showing 1 of 2 recipes");
  expect(fieldValue("Title")).toBe("soup");
  expect(screen.getByRole("button", { name: "Remove Savory" })).toBeTruthy();
});

test("searches by the tags people use, and suggests them and their ingredients in the form", async () => {
  const router = openList("/recipes/ada");
  await heading("Your recipes");
  fireEvent.change(screen.getByLabelText("Tags"), { target: { value: "week" } });
  fireEvent.click(screen.getByRole("option", { name: "Weeknight" }));
  fireEvent.change(screen.getByLabelText("Tags"), { target: { value: "savory" } }); // Not added yet, but searched by.
  fireEvent.click(screen.getByRole("button", { name: "Search" }));
  await says("Showing 1 of 2 recipes");
  expect(router.state.location.search).toBe("?tag=Weeknight&tag=Savory");
  expect(fieldValue("Tags")).toBe("");

  fireEvent.click(screen.getByRole("link", { name: "Add a recipe" }));
  await heading("Add a recipe");
  fireEvent.change(screen.getByLabelText("Tags (optional)"), { target: { value: "week" } });
  expect(screen.getByRole("option", { name: "Weeknight" })).toBeTruthy();
  fireEvent.change(screen.getByLabelText("Name"), { target: { value: "flo" } });
  expect(screen.getByRole("option", { name: "flour" })).toBeTruthy();
});

test.each([404, 500])("still opens the form, with the common tags, when the list answers %i", async (status) => {
  const answers = { "/api/recipes/ada": () => new Response(null, { status }), "/api/recipes/ada/soup": () => Response.json(soup) };
  const router = open("/recipes/new", signedIn, answers);
  await heading("Add a recipe");
  fireEvent.change(screen.getByLabelText("Tags (optional)"), { target: { value: "ital" } });
  expect(screen.getByRole("option", { name: "Italian" })).toBeTruthy();

  await act(() => router.navigate("/recipes/ada/soup/edit"));
  await heading("Edit Soup");
});

test("goes back to the search before, and not to the same one twice", async () => {
  const router = openList("/recipes/ada?title=soup");
  await heading("Your recipes");
  fireEvent.change(screen.getByLabelText("Title"), { target: { value: "cake" } });
  fireEvent.click(screen.getByRole("button", { name: "Search" }));
  await waitFor(() => { expect(results()).toEqual(["Cake"]); });
  await act(async () => { fireEvent.click(screen.getByRole("button", { name: "Search" })); await Promise.resolve(); });
  await waitFor(() => { expect(router.state.navigation.state).toBe("idle"); });

  await act(() => router.navigate(-1));
  await waitFor(() => { expect(results()).toEqual(["Soup"]); });
  expect(fieldValue("Title")).toBe("soup");
});

test.each(["stew", "麻婆豆腐"])("corrects an earlier address of a recipe to %s", async (slug) => {
  const answer = () => Response.json({ ...soup, slug });
  const router = open("/recipes/ada/soup", signedIn, {
    "/api/recipes/ada/soup": answer,
    [`/api/recipes/ada/${encodeURIComponent(slug)}`]: answer,
  });

  await heading("Soup");
  expect(decodeURIComponent(router.state.location.pathname)).toBe(`/recipes/ada/${slug}`);
});

test.each(["/recipes/grace", "/recipes/ada/pie", "/recipes/ada/pie/edit", "/recipes/ada/pie/delete", "/recipes/..%2Fme", "/recipes/ada/..%2F..%2Fme"])("says when there is nothing at %s", async (address) => {
  open(address, signedIn);

  await heading("Page not found");
});

const stew = {
  ...soup,
  title: "Stew",
  description: "Warm",
  tags: [],
  servings: 4,
  macros: { calories: 320, protein: 12.5, carbs: 40, fat: 0 },
  ingredients: [
    ...soup.ingredients,
    { amount: null, unit: null, amountText: null, toTaste: true, optional: false, name: "salt", food: null, linkedRecipeId: null },
    { amount: null, unit: null, amountText: "a handful", toTaste: false, optional: true, name: "parsley", food: null, linkedRecipeId: null },
  ],
};

/** Uses two recipes, of which one was renamed since. */
const pizza = {
  ...soup,
  title: "Pizza",
  servings: 2,
  linkedRecipes: [{ id: "7", slug: "sourdough", title: "Sourdough" }, { id: "8", slug: "麻婆豆腐", title: "麻婆豆腐" }],
  ingredients: [
    { ...soup.ingredients[0], name: "pizza dough", linkedRecipeId: "7" },
    { amount: null, unit: null, amountText: "a little", toTaste: false, optional: true, name: "tofu", food: null, linkedRecipeId: "8" },
    { ...soup.ingredients[0], name: "cheese" },
  ],
};

test("leads from an ingredient to the recipe that it links to, also when scaled", async () => {
  const router = open("/recipes/ada/soup?by=people&amount=6", signedIn, {
    "/api/recipes/ada/soup": () => Response.json(pizza),
    "/api/recipes/ada/sourdough": () => Response.json({ ...soup, id: "7", slug: "sourdough", title: "Sourdough" }),
  });
  await heading("Pizza");
  expect(screen.getAllByRole("listitem").slice(0, 3).map(({ textContent }) => textContent)).toEqual(["1 1/2 liters pizza dough", "tofu, a little (optional)", "1 1/2 liters cheese"]);
  expect(screen.queryByRole("link", { name: "cheese" })).toBeNull();
  expect(screen.getByRole("link", { name: "tofu" }).getAttribute("href")).toBe(`/recipes/ada/${encodeURIComponent("麻婆豆腐")}`);

  fireEvent.click(screen.getByRole("link", { name: "pizza dough" }));
  await heading("Sourdough");
  expect(router.state.location).toMatchObject({ pathname: "/recipes/ada/sourdough", search: "" });
});

test("shows a link when editing, and doesn't suggest the recipe itself", async () => {
  const other = { ...listed, id: "9", slug: "soup-stock", title: "Soup stock" };
  open("/recipes/ada/soup/edit", signedIn, { "/api/recipes/ada/soup": () => Response.json({ ...soup, usedIn: [other] }), "/api/recipes/ada": () => Response.json([listed, other]) });
  await heading("Edit Soup");
  expect(screen.queryByText(/^Links to/)).toBeNull();
  type("Name", "soup");
  expect(screen.getAllByRole("option", { name: /recipe/ }).map(({ textContent }) => textContent)).toEqual(["Soup stock (your recipe)"]);
});

/** Opens the stew, which serves 4. */
const openStew = (search = "") => open(`/recipes/ada/soup${search}`, signedIn, { "/api/recipes/ada/soup": () => Response.json(stew) });
const firstItem = () => screen.getAllByRole("listitem")[0]?.textContent;
const type = (label: string, value: string) => { fireEvent.change(screen.getByLabelText(label), { target: { value } }); };
const press = (name: string) => { fireEvent.click(screen.getByRole("button", { name })); };

test("shows the macros of one serving, which stay the same when scaling", async () => {
  openStew("?by=people&amount=8");
  const list = (await screen.findByRole("heading", { name: "Macros per serving" })).nextElementSibling;
  expect([...(list?.children ?? [])].map(({ textContent }) => textContent)).toEqual(["Calories: 320", "Protein: 12.5 g", "Carbs: 40 g", "Fat: 0 g"]);
  expect(screen.queryByText(/Calculated from/)).toBeNull();
});

const butter = { id: 5, name: "Butter, salted", calories: 717, protein: 0.85, carbs: 0.06, fat: 81.11, weights: { tbsp: 14.2 } };
const calculated = {
  ...stew,
  macrosWithOptional: [{ name: "butter", macros: { calories: 400, protein: 12.6, carbs: 40, fat: 9.1 } }],
  ingredients: [
    { ...stew.ingredients[0], food: { id: null, label: { grams: 30, calories: 120, protein: 1.5, carbs: 1, fat: 12 }, grams: 500 } },
    { ...stew.ingredients[0], name: "butter", optional: true, food: { id: 5, label: null, grams: 45 } },
  ],
  foods: [butter],
};

test("shows what a serving contains with an optional ingredient", async () => {
  open("/recipes/ada/soup", signedIn, { "/api/recipes/ada/soup": () => Response.json(calculated) });
  const list = (await screen.findByRole("heading", { name: "Macros per serving" })).nextElementSibling;
  expect(list?.lastElementChild?.textContent).toBe("with butter: 400 calories, 12.6 g protein, 40 g carbs, 9.1 g fat");
  expect(screen.getByText("Calculated from the ingredients, without the optional ones.")).toBeTruthy();
});

test("says why the macros can't be calculated", async () => {
  const macrosProblem = "They can't be calculated, because \"Dough\" has no macros.";
  open("/recipes/ada/soup", signedIn, { "/api/recipes/ada/soup": () => Response.json({ ...calculated, macros: null, macrosWithOptional: [], macrosProblem }) });
  const title = await screen.findByRole("heading", { name: "Macros per serving" });
  expect(title.nextElementSibling?.textContent).toBe(macrosProblem);
  expect(screen.queryByText(/^Calculated from/)).toBeNull();
});

test("shows the servings of linked recipes when editing, and asks for a food when one was deleted", async () => {
  const dough = { id: "7", slug: "dough", title: "Dough", servings: 4, hasMacros: true };
  const servings = (count: number) => ({ id: null, label: null, grams: null, servings: count });
  const one = { ...soup.ingredients[0], unit: null, linkedRecipeId: "7" };
  const ingredients = [
    { ...one, name: "dough", food: servings(1.333) },
    { ...one, name: "maybe dough", optional: true },
    { ...one, name: "old dough", food: servings(3), linkedRecipeId: null },
  ];
  const recipe = { ...stew, macros: null, macrosProblem: "They can't be calculated.", linkedRecipes: [dough], ingredients };
  open("/recipes/ada/soup/edit", signedIn, { "/api/recipes/ada/soup": () => Response.json(recipe) });
  await heading("Edit Stew");
  expect(fieldValue("Where they come from")).toBe("calculated");
  expect([fieldValue("Servings of Dough"), fieldValue("Servings of Dough (optional)")]).toEqual(["1 1/3", ""]);
  press("Save recipe");
  expect(document.activeElement).toBe(screen.getByLabelText("Food")); // Of the old dough.
  expect(screen.getByText("Pick a food from the suggestions, or copy from its label.")).toBeTruthy();
});

test("shows the foods and weights when editing calculated macros", async () => {
  open("/recipes/ada/soup/edit", signedIn, { "/api/recipes/ada/soup": () => Response.json(calculated) });
  await heading("Edit Stew");
  expect(fieldValue("Where they come from")).toBe("calculated");
  expect(["Serving size (g)", "Calories", "Protein (g)", "Carbs (g)", "Fat (g)"].map(fieldValue)).toEqual(["30", "120", "1.5", "1", "12"]);
  expect(fieldValue("Food (optional)")).toBe("Butter, salted");
  expect(screen.getAllByLabelText<HTMLInputElement>("Total weight (g)").map(({ value }) => value)).toEqual(["500", "45"]);
  type("Where they come from", "typed");
  expect(fieldValue("Calories")).toBe(""); // What was calculated isn't what someone typed.
});

test("shows the macros when editing a recipe", async () => {
  open("/recipes/ada/soup/edit", signedIn, { "/api/recipes/ada/soup": () => Response.json(stew) });
  await heading("Edit Stew");
  expect(["Servings", "Calories", "Protein (g)", "Carbs (g)", "Fat (g)"].map(fieldValue)).toEqual(["4", "320", "12.5", "40", "0"]);
});

test("remembers the foods of other recipes when adding one", async () => {
  open("/recipes/new", signedIn, { "/api/ingredients": () => Response.json(calculated) });
  await heading("Add a recipe");
  type("Name", "Butter");
  press("Add macros");
  expect(fieldValue("Food")).toBe("Butter, salted");
});

test("scales a recipe by people and by an ingredient, and goes back", async () => {
  const router = openStew();
  await heading("Stew");
  expect(screen.queryByLabelText("Scale by")).toBeNull();
  press("Scale this recipe");
  expect(document.activeElement).toBe(screen.getByLabelText("Scale by"));
  await says("Showing the amounts as saved.");
  expect(fieldValue("How many people")).toBe("4");
  const choices = [...screen.getByLabelText<HTMLSelectElement>("Scale by").options].map(({ text }) => text);
  expect(choices).toEqual(["Number of people", "1/2 liter stock"]);

  type("How many people", "8");
  expect(firstItem()).toBe("1/2 liter stock"); // Nothing changes before scaling.
  press("Scale");
  await says("Showing amounts for 8 people.");
  expect(firstItem()).toBe("1 liter stock");
  expect(router.state.location.search).toBe("?by=people&amount=8");

  type("Scale by", "ingredient-1");
  expect(fieldValue("How much you have (liters)")).toBe("1/2");
  type("How much you have (liters)", "1/4");
  press("Scale");
  await says("Showing amounts for 1/4 liter stock, enough for 2 people.");
  expect(firstItem()).toBe("1/4 liter stock");

  await act(() => router.navigate(-1));
  await says("Showing amounts for 8 people.");
  expect(fieldValue("How many people")).toBe("8");

  press("Reset");
  await says("Showing the amounts as saved.");
  expect([firstItem(), fieldValue("How many people"), router.state.location.search]).toEqual(["1/2 liter stock", "4", ""]);
});

test("says what is wrong with an amount, and keeps the scale", async () => {
  openStew("?by=people&amount=8");
  await heading("Stew");
  type("How many people", "2.5");
  press("Scale");

  const field = screen.getByLabelText("How many people");
  expect(document.activeElement).toBe(field);
  expect(field.getAttribute("aria-invalid")).toBe("true");
  expect(screen.getByText("Enter a whole number from 1 to 1000.")).toBeTruthy();
  await says("Check the amount you entered. Showing amounts for 8 people.");
  expect(document.title).toBe("Error: Stew - LifeSync Recipes");
  expect(firstItem()).toBe("1 liter stock");

  type("Scale by", "ingredient-1");
  await says("Showing amounts for 8 people.");
  expect(document.title).toBe("Stew - LifeSync Recipes");
  type("How much you have (liters)", "some");
  press("Scale");
  expect(screen.getByText("Enter an amount like 2, 1.5 or 1/2.")).toBeTruthy();
});

test.each(["?by=people&amount=0", "?by=ingredient-2&amount=3", "?by=ingredient-9&amount=3", "?amount=3", "?by=people"])("ignores the scale %s", async (search) => {
  openStew(search);
  await heading("Stew");
  press("Scale this recipe");
  await says("Showing the amounts as saved.");
  expect([firstItem(), fieldValue("How many people")]).toEqual(["1/2 liter stock", "4"]);
});

test("shows the scale form when going forward to a scale", async () => {
  const router = openStew();
  await heading("Stew");
  await act(() => router.navigate("?by=people&amount=8"));

  await says("Showing amounts for 8 people.");
  expect(fieldValue("How many people")).toBe("8");
});

test.each([soup, { ...stew, ingredients: stew.ingredients.slice(1) }])("doesn't offer to scale $title when it can't", async (recipe) => {
  open("/recipes/ada/soup?by=people&amount=8", signedIn, { "/api/recipes/ada/soup": () => Response.json(recipe) });
  await heading(recipe.title);
  expect(screen.queryByRole("button", { name: "Scale this recipe" })).toBeNull();
  expect(screen.queryByLabelText("Scale by")).toBeNull();
});

test("starts again when going straight from one recipe to another", async () => {
  const router = open("/recipes/ada/soup", signedIn, {
    "/api/recipes/ada/soup": () => Response.json(stew),
    "/api/recipes/ada/pie": () => Response.json({ ...stew, id: "2", slug: "pie", title: "Pie", servings: 6 }),
    "/api/recipes/ada/tea": () => Response.json({ ...soup, id: "3", slug: "tea", title: "Tea" }),
  });
  await heading("Stew");
  press("Scale this recipe");
  type("How many people", "2.5");
  press("Scale");
  expect(document.title).toBe("Error: Stew - LifeSync Recipes");

  await act(() => router.navigate("/recipes/ada/pie"));
  await heading("Pie");
  press("Scale this recipe"); // Closed again.
  await says("Showing the amounts as saved.");
  expect([fieldValue("How many people"), document.title]).toEqual(["6", "Pie - LifeSync Recipes"]);

  type("How many people", "0");
  press("Scale");
  expect(document.title).toBe("Error: Pie - LifeSync Recipes");
  await act(() => router.navigate("/recipes/ada/tea")); // Has no form to clear the error.
  await heading("Tea");
  expect(document.title).toBe("Tea - LifeSync Recipes");
});

test.each([soup, stew, pizza])("opens $title for editing with everything filled in", async (recipe) => {
  let sent: { updatedAtUtc: string; recipe: object } | undefined;
  open("/recipes/ada/soup", signedIn, {
    "/api/recipes/ada/soup": () => Response.json(recipe),
    "/api/recipes/ada/broth": () => Response.json({ ...recipe, title: "Broth", slug: "broth" }),
    "/api/recipes/1": (request) => {
      sent = JSON.parse(request?.body as string) as typeof sent;
      return Response.json({ username: "ada", slug: "broth" });
    },
  });
  fireEvent.click(await screen.findByRole("link", { name: "Edit recipe" }));
  await heading(`Edit ${recipe.title}`);
  expect(screen.queryByLabelText("Description (optional)") !== null).toBe(recipe.description !== null);
  const plain = recipe.ingredients.filter(({ toTaste, amountText, optional }) => !toTaste && amountText === null && !optional);
  expect(screen.getAllByRole("button", { name: /^More options/ })).toHaveLength(plain.length); // The others already show them.
  fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Broth" } });
  fireEvent.click(screen.getByRole("button", { name: "Save recipe" }));

  await heading("Broth"); // At its new address.
  const { id, username, slug, macrosWithOptional, macrosProblem, foods, linkedRecipes, usedIn } = recipe; // The server works these out.
  expect({ id, username, slug, macrosWithOptional, macrosProblem, foods, linkedRecipes, usedIn, updatedAtUtc: sent?.updatedAtUtc, ...sent?.recipe }).toEqual({ ...recipe, title: "Broth" });
});

test.each([
  [409, "changed somewhere else"],
  [404, "has been deleted"],
])("keeps the changes when the server answers %i to an edit", async (status, message) => {
  open("/recipes/ada/soup/edit", signedIn, {
    "/api/recipes/ada/soup": () => Response.json(soup),
    "/api/recipes/1": () => new Response(null, { status }),
  });
  await heading("Edit Soup");
  fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Broth" } });
  fireEvent.click(screen.getByRole("button", { name: "Save recipe" }));

  expect((await screen.findByRole("alert")).textContent).toContain(message);
  expect(screen.getByLabelText<HTMLInputElement>("Title").value).toBe("Broth");
});

test("leaves the recipe alone when editing is cancelled", async () => {
  open("/recipes/ada/soup/edit", signedIn, { "/api/recipes/ada/soup": () => Response.json(soup) });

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
  open("/recipes/ada/soup", signedIn, { "/api/recipes/ada/soup": () => Response.json(soup), "/api/recipes/1": answer });
  fireEvent.click(await screen.findByRole("link", { name: "Delete recipe" }));
  await heading("Delete Soup?");
  expect(vi.mocked(fetch).mock.calls.some(([, request]) => request?.method === "DELETE")).toBe(false);
  fireEvent.click(screen.getByRole("button", { name: "Delete recipe" }));
}

test.each([
  [["Stew"], "1 of your recipes uses it as an ingredient. Its name will stay there, but without a link:"],
  [["Pie", "Stew"], "2 of your recipes use it as an ingredient. Its name will stay there, but without a link:"],
])("says before deleting that %s use the recipe", async (titles, message) => {
  const usedIn = titles.map((title) => ({ id: title, slug: title.toLowerCase(), title }));
  open("/recipes/ada/soup/delete", signedIn, { "/api/recipes/ada/soup": () => Response.json({ ...soup, usedIn }) });
  await heading("Delete Soup?");
  expect(screen.getByText(message)).toBeTruthy();
  expect(screen.getAllByRole("listitem").map(({ textContent }) => textContent)).toEqual(titles);
  expect(screen.getByRole("link", { name: "Stew" }).getAttribute("href")).toBe("/recipes/ada/stew");
});

test("says nothing about other recipes when none use the one to delete", async () => {
  open("/recipes/ada/soup/delete", signedIn, { "/api/recipes/ada/soup": () => Response.json(soup) });
  await heading("Delete Soup?");
  expect(screen.queryByText(/as an ingredient/)).toBeNull();
});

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
