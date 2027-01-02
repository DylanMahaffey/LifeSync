import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { canPlan, suggestRecipes, weekAddress, weekToPlan, type Meal } from "./meals";
import type { RecipeLink } from "./recipes";
import { routes } from "./routes";

// A week from Monday, January 4 to Sunday, January 10, 2027.
const monday = "2027-01-04";
const wednesday = "2027-01-06";
const friday = "2027-01-08";
const sunday = "2027-01-10";
const nextWeek = "2027-01-13";

const meal = (date: string, changes: Partial<Meal> = {}): Meal => ({ id: `meal-${date}`, date, time: null, name: "Leftovers", recipe: null, ...changes });
const recipe = (id: string, title: string, slug: string): RecipeLink => ({ id, title, slug, servings: null, hasMacros: false });

const setToday = (date: string) => vi.useFakeTimers({ toFake: ["Date"], now: new Date(`${date}T12:00:00`) });

beforeEach(() => { setToday(wednesday); });

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test("asks for this week when it has no meals, and for next week once this one is nearly over", () => {
  const both = [meal(monday), meal(nextWeek)];
  const ask = (meals: Meal[]) => [monday, "2027-01-07", friday, sunday].map((today) => weekToPlan(meals, today));
  expect(ask([])).toEqual(["this", "this", "this", "next"]);
  expect(ask([meal(monday)])).toEqual([null, null, "next", "next"]);
  expect(ask([meal(nextWeek)])).toEqual(["this", "this", "this", null]);
  expect(ask(both)).toEqual([null, null, null, null]);
  expect(ask([meal("2027-01-03")])).toEqual(ask([])); // Last week, on a page that was left open.
});

test("plans from today until the end of next week", () => {
  const dates = ["2027-01-05", wednesday, sunday, "2027-01-17", "2027-01-18", "soon"];
  expect(dates.map((date) => canPlan(date, wednesday))).toEqual([false, true, true, true, false, false]);
  expect(canPlan("2027-01-18", "2027-01-11")).toBe(true); // A Monday later, there is another week.
  expect([monday, sunday, "2027-01-11"].map((date) => weekAddress(date, wednesday))).toEqual(["/meals", "/meals", "/meals/next"]);
});

test("suggests recipes by any word, and tells those with the same title apart", () => {
  const recipes = [recipe("1", "Tomato soup", "tomato-soup"), recipe("2", "Cake", "cake"), recipe("3", "Cake", "cake-2")];
  const suggest = (typed: string) => suggestRecipes(typed, recipes).map(({ text }) => text);
  expect(suggest("")).toEqual(["Cake (cake-2)", "Cake (cake)", "Tomato soup"].toSorted((a, b) => a.localeCompare(b)));
  expect(suggest("sou ")).toEqual(["Tomato soup"]);
});

/** Opens the app with these meals and one recipe. Returns what was sent to the server. */
function open(address: string, meals: Meal[] | null = []) {
  const sent: { method: string; url: string; body: unknown }[] = [];
  const soup = { id: "r1", username: "ada", slug: "soup", title: "Soup", tags: [], ingredientNames: [], servings: null, hasMacros: false };
  vi.stubGlobal("fetch", vi.fn((url: string, request?: RequestInit) => {
    if (request) {
      sent.push({ method: request.method ?? "", url, body: typeof request.body === "string" ? JSON.parse(request.body) : null });
      return Promise.resolve(request.method === "DELETE" ? new Response(null, { status: 204 }) : Response.json({ id: "x" }));
    }

    const answers: Record<string, unknown> = {
      "/api/me": { name: "Ada Lovelace", username: "ada" },
      "/api/recipes/ada": [soup],
      ...(meals && { "/api/meals?from=2027-01-04": meals }),
      ...Object.fromEntries((meals ?? []).map((each) => [`/api/meals/${each.id}`, each])),
    };
    return Promise.resolve(url in answers ? Response.json(answers[url]) : new Response(null, { status: url.startsWith("/api/meals?") ? 500 : 404 }));
  }));
  const router = createMemoryRouter(routes, { initialEntries: [address] });
  render(<RouterProvider router={router} />);
  return { router, sent };
}

const heading = (name: string) => screen.findByRole("heading", { level: 1, name });
const day = (name: RegExp) => within(screen.getByRole("heading", { level: 2, name }).closest("li") as HTMLElement);
const press = (name: string) => { fireEvent.click(screen.getByRole("button", { name })); };
const type = (label: string, value: string) => { fireEvent.change(screen.getByLabelText(label), { target: { value } }); };

test("the start page asks to plan, and always links to the plan", async () => {
  const { router } = open("/");
  await heading("Your recipes");
  expect(screen.getByRole("heading", { name: "Plan the rest of your week" })).toBeTruthy();
  expect(screen.getByRole("link", { name: "Meal plan" }).getAttribute("href")).toBe("/meals");
  fireEvent.click(screen.getByRole("link", { name: "Plan this week" }));
  await heading("This week's meals");
  expect(router.state.location.pathname).toBe("/meals");
});

test("the start page asks for next week near the end of the week", async () => {
  setToday(friday);
  open("/", [meal(monday)]);
  await heading("Your recipes");
  expect(screen.getByRole("link", { name: "Plan next week" }).getAttribute("href")).toBe("/meals/next");
});

test("the start page shows recipes without asking when the meals can't be loaded", async () => {
  open("/", null);
  await heading("Your recipes");
  expect(screen.getByRole("link", { name: "Soup" })).toBeTruthy();
  expect(screen.queryByRole("heading", { name: /^Plan/ })).toBeNull();
});

test("shows a week with times and links, and adds only from today on", async () => {
  open("/meals", [
    meal(monday),
    meal(wednesday, { id: "a", name: "Soup", time: "18:30:00", recipe: { id: "r1", username: "ada", slug: "soup" } }),
    meal(nextWeek, { name: "Pizza" }),
  ]);
  await heading("This week's meals");
  expect(day(/Monday/).getByText("Leftovers")).toBeTruthy();
  expect(day(/Monday/).queryByText("Add a meal")).toBeNull();
  expect(day(/Today, Wednesday/).getByText(/^6:30.PM:/)).toBeTruthy();
  expect(screen.getByRole("link", { name: "Soup" }).getAttribute("href")).toBe("/recipes/ada/soup");
  expect(screen.getByRole("link", { name: "Change Soup on Wednesday" }).getAttribute("href")).toBe("/meals/a/edit");
  expect(screen.getAllByText("Add a meal")).toHaveLength(5);
  expect(screen.queryByText("Pizza")).toBeNull();

  fireEvent.click(screen.getByRole("link", { name: "Next week" }));
  await heading("Next week's meals");
  expect(day(/Wednesday/).getByText("Pizza")).toBeTruthy();
  expect(screen.getAllByText("Add a meal")).toHaveLength(7);
});

test("adds a meal with only a name, and goes back to its week", async () => {
  const { router, sent } = open(`/meals/${nextWeek}/new`);
  await heading("Add a meal for Wednesday, January 13, 2027");
  expect(screen.queryByLabelText("Time")).toBeNull();
  press("Save meal");
  expect(screen.getByText("Enter what the meal is.")).toBeTruthy();
  expect(document.activeElement).toBe(screen.getByLabelText("Meal"));

  type("Meal", " Leftovers ");
  press("Save meal");
  await heading("Next week's meals");
  expect(router.state.location.pathname).toBe("/meals/next");
  expect(sent).toEqual([{ method: "POST", url: "/api/meals", body: { id: expect.any(String) as string, date: nextWeek, meal: { name: "Leftovers", time: null, recipeId: null } } }]);
});

test("keeps what was typed for today when midnight passes", async () => {
  open(`/meals/${wednesday}/new`);
  await heading("Add a meal for Wednesday, January 6, 2027");
  type("Meal", "Late snack");
  setToday("2027-01-07");
  fireEvent(document, new Event("visibilitychange"));
  expect(screen.getByLabelText<HTMLInputElement>("Meal").value).toBe("Late snack");
});

test("links to a recipe only when it is picked, until the name is typed over", async () => {
  const { sent } = open(`/meals/${wednesday}/new`);
  await heading("Add a meal for Wednesday, January 6, 2027");
  type("Meal", "Soup");
  expect(screen.queryByText("Links to your recipe")).toBeNull();
  fireEvent.click(screen.getByRole("option", { name: "Soup" }));
  expect(screen.getByText("Links to your recipe")).toBeTruthy();
  type("Meal", "Soup and bread");
  expect(screen.queryByText("Links to your recipe")).toBeNull();

  type("Meal", "sou");
  fireEvent.click(screen.getByRole("option", { name: "Soup" }));
  press("Save meal");
  await waitFor(() => { expect(sent).toMatchObject([{ body: { meal: { name: "Soup", recipeId: "r1" } } }]); });
});

test("a time is asked for only after a press, and can be removed", async () => {
  const { sent } = open(`/meals/${wednesday}/new`);
  await heading("Add a meal for Wednesday, January 6, 2027");
  type("Meal", "Snack");
  press("Add a time");
  expect(document.activeElement).toBe(screen.getByLabelText("Time"));
  press("Save meal");
  expect(screen.getByText("Enter the whole time, or remove it.")).toBeTruthy();
  press("Remove time");
  expect(document.activeElement).toBe(screen.getByRole("button", { name: "Add a time" }));
  press("Add a time");
  type("Time", "15:45");
  press("Save meal");
  await waitFor(() => { expect(sent).toMatchObject([{ body: { meal: { name: "Snack", time: "15:45" } } }]); });
});

test("changes and deletes a meal", async () => {
  const { router, sent } = open("/meals/a/edit", [meal(wednesday, { id: "a", name: "Soup", time: "18:30:00", recipe: { id: "r1", username: "ada", slug: "soup" } })]);
  await heading("Change the meal for Wednesday, January 6, 2027");
  expect(screen.getByLabelText<HTMLInputElement>("Time").value).toBe("18:30");
  press("Remove time");
  press("Save meal");
  await heading("This week's meals");
  expect(sent).toEqual([{ method: "PUT", url: "/api/meals/a", body: { name: "Soup", time: null, recipeId: "r1" } }]);

  await act(() => router.navigate("/meals/a/edit"));
  fireEvent.click(await screen.findByRole("link", { name: "Delete meal" }));
  await heading("Delete Soup?");
  expect(screen.getByText(/The recipe itself stays/)).toBeTruthy();
  press("Delete meal");
  await heading("This week's meals");
  expect(sent.at(-1)).toMatchObject({ method: "DELETE", url: "/api/meals/a" });
});

test.each(["/meals/2027-01-05/new", "/meals/2027-01-18/new", "/meals/soon/new", "/meals/gone/edit", "/meals/gone/delete"])("%s isn't found", async (address) => {
  open(address);
  await heading("Page not found");
});
