import { expect, test } from "vitest";
import { emptySearch, findRecipes, readSearch, writeSearch, type RecipeSearch } from "./recipeSearch";
import type { ListedRecipe } from "./recipes";

const recipe = (title: string, kind: Partial<ListedRecipe>): ListedRecipe => ({
  id: title, username: "ada", slug: "", title, taste: "savory", method: "cooking", cuisine: null, ingredientNames: [], ...kind,
});

const recipes = [
  recipe("Mom's Tomato Soup", { ingredientNames: ["Tomatoes", "Chicken stock"] }),
  recipe("Crème brûlée", { taste: "sweet", method: "baking", cuisine: "french", ingredientNames: ["Heavy cream", "Eggs"] }),
  recipe("Shrimp pancakes", { taste: "both", method: "both", cuisine: "korean", ingredientNames: ["Shrimp", "Flour", "Chicken eggs"] }),
  recipe("がんも", { cuisine: "japanese" }),
];

const [soup, creme, pancakes, ganmo] = recipes.map(({ title }) => title);

test.each<[Partial<RecipeSearch>, (string | undefined)[]]>([
  [{}, [soup, creme, pancakes, ganmo]],
  [{ title: "SOUP" }, [soup]],
  [{ title: "soup  tomato" }, [soup]],
  [{ title: "soup shrimp" }, []],
  [{ title: "moms" }, [soup]],
  [{ title: "mom’s" }, [soup]],
  [{ title: "creme brulee" }, [creme]],
  [{ title: "crème" }, [creme]],
  [{ title: "が" }, [ganmo]],
  [{ title: "か" }, []], // A different letter, not one without its accent.
  [{ title: "(" }, []],
  [{ title: "chicken" }, []], // Only an ingredient.
  [{ ingredient: "chicken" }, [soup, pancakes]],
  [{ ingredient: "shrimp" }, [pancakes]],
  [{ ingredient: "tomato" }, [soup]],
  [{ ingredient: "stock chicken" }, [soup]],
  [{ ingredient: "chicken tomatoes" }, []], // Two ingredients, not one.
  [{ taste: "sweet" }, [creme, pancakes]],
  [{ taste: "savory" }, [soup, pancakes, ganmo]],
  [{ method: "baking" }, [creme, pancakes]],
  [{ cuisine: "french" }, [creme]],
  [{ ingredient: "chicken", taste: "sweet", cuisine: "korean" }, [pancakes]],
])("finds recipes by %o", (search, titles) => {
  expect(findRecipes(recipes, { ...emptySearch, ...search }).map(({ title }) => title)).toEqual(titles);
});

test("keeps a search in the address", () => {
  const search: RecipeSearch = { title: "salt & pepper", ingredient: "crème", taste: "sweet", method: "baking", cuisine: "french" };

  expect(readSearch(new URLSearchParams(writeSearch(search)))).toEqual(search);
  expect(writeSearch({ ...emptySearch, title: " soup " })).toBe("?title=soup");
  expect(writeSearch({ ...emptySearch, title: " " })).toBe("");
});

test("leaves out choices that don't exist", () => {
  expect(readSearch(new URLSearchParams("?taste=both&method=toString&cuisine=martian&page=2"))).toEqual(emptySearch);
});
