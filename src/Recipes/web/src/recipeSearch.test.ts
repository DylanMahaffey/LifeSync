import { expect, test } from "vitest";
import { emptySearch, findRecipes, readSearch, writeSearch, type RecipeSearch } from "./recipeSearch";
import type { ListedRecipe } from "./recipes";

const recipe = (title: string, kind: Partial<ListedRecipe>): ListedRecipe => ({
  id: title, username: "ada", slug: "", title, tags: ["Savory"], ingredientNames: [], servings: null, hasMacros: false, ...kind,
});

const recipes = [
  recipe("Mom's Tomato Soup", { ingredientNames: ["Tomatoes", "Chicken stock"], servings: null, hasMacros: false }),
  recipe("Crème brûlée", { tags: ["Sweet", "Baking", "French"], ingredientNames: ["Heavy cream", "Eggs"], servings: null, hasMacros: false }),
  recipe("Shrimp pancakes", { tags: ["Sweet", "Savory", "Korean", "Crowd-pleaser"], ingredientNames: ["Shrimp", "Flour", "Chicken eggs"], servings: null, hasMacros: false }),
  recipe("がんも", { tags: [] }),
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
  [{ tags: ["Sweet"] }, [creme, pancakes]],
  [{ tags: ["Sweet", "Savory"] }, [pancakes]], // Every tag, not just one.
  [{ tags: ["crowd-PLEASER"] }, [pancakes]],
  [{ tags: ["Sweet", "Thai"] }, []],
  [{ tags: ["Kor"] }, []], // Whole tags only.
  [{ ingredient: "chicken", tags: ["Korean"] }, [pancakes]],
])("finds recipes by %o", (search, titles) => {
  expect(findRecipes(recipes, { ...emptySearch, ...search }).map(({ title }) => title)).toEqual(titles);
});

test("keeps a search in the address", () => {
  const search: RecipeSearch = { title: "salt & pepper", ingredient: "crème", tags: ["Sweet", "Salt & pepper, please"] };

  expect(readSearch(new URLSearchParams(writeSearch(search)))).toEqual(search);
  expect(writeSearch({ ...emptySearch, title: " soup " })).toBe("?title=soup");
  expect(writeSearch({ ...emptySearch, title: " " })).toBe("");
});

test("leaves out empty and repeated tags, and searches from before there were tags", () => {
  expect(readSearch(new URLSearchParams("?tag=Thai&tag=&tag=+thai&taste=sweet&page=2"))).toEqual({ ...emptySearch, tags: ["Thai"] });
});
