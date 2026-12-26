import { fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import { beforeEach, expect, test, vi } from "vitest";
import { TagField } from "./TagField";
import { knownTags } from "./tags";

const submitted = vi.fn();

function Example() {
  const [{ tags, typed }, setValue] = useState<{ tags: string[]; typed: string }>({ tags: [], typed: "" });
  return (
    <form onSubmit={(event) => { event.preventDefault(); submitted(); }}>
      <TagField name="tags" label="Tags" tags={tags} typed={typed} known={["Baking", "Italian", "Indian"]} onChange={(newTags, newTyped) => { setValue({ tags: newTags, typed: newTyped }); }} />
      <button>Save</button>
    </form>
  );
}

beforeEach(() => {
  submitted.mockReset();
  Element.prototype.scrollIntoView = vi.fn(); // The simulated browser doesn't have it.
  render(<Example />);
});

const field = () => screen.getByRole<HTMLInputElement>("combobox", { name: "Tags" });
const type = (value: string) => { fireEvent.change(field(), { target: { value } }); };
/** Returns whether the browser would still do what the key normally does, such as sending the form. */
const press = (key: string, options = {}) => fireEvent.keyDown(field(), { key, ...options });
const options = () => screen.queryAllByRole("option").map(({ textContent }) => textContent);
const active = () => document.getElementById(field().getAttribute("aria-activedescendant") ?? "")?.textContent;
const chosen = () => screen.queryAllByRole("button", { name: /^Remove/ }).map((button) => button.getAttribute("aria-label")?.slice("Remove ".length));

test("suggests tags while typing, and moves through them with the arrow keys", () => {
  expect(options()).toEqual([]);
  type("i");
  expect(options()).toEqual(["Baking", "Italian", "Indian"]);
  expect(active()).toBeUndefined();
  type("ian");
  expect(options()).toEqual(["Italian", "Indian"]);

  press("ArrowDown");
  expect(active()).toBe("Italian");
  press("ArrowDown");
  press("ArrowDown");
  expect(active()).toBe("Italian"); // Starts again at the top.
  press("ArrowUp");
  expect(active()).toBe("Indian");
  press("Enter");

  expect(chosen()).toEqual(["Indian"]);
  expect([field().value, field().getAttribute("aria-expanded"), options()]).toEqual(["", "false", []]);
  expect(screen.getByText("Added Indian.")).toBeTruthy();
});

test("shows every tag that isn't chosen yet with the arrow keys or a click, and hides them again", () => {
  type("baking,");
  press("ArrowUp");
  expect(options()).toEqual(["Italian", "Indian"]);
  expect(active()).toBe("Indian");
  expect(press("Escape")).toBe(false);
  expect(options()).toEqual([]);

  fireEvent.click(field());
  expect(options()).toEqual(["Italian", "Indian"]);
  fireEvent.blur(field());
  expect(options()).toEqual([]);
});

test("adds people's own tags, and spells known ones the same way", () => {
  type("Date night");
  press("Enter");
  type(" ITALIAN ,Thai, d");
  expect(field().value).toBe(" d");
  type("date Night");
  press("Enter");

  expect(chosen()).toEqual(["Date night", "Italian", "Thai"]);
});

test("only sends the form with Enter when nothing is typed", () => {
  type("Thai");
  expect(press("Enter")).toBe(false);
  expect(press("Enter")).toBe(true);
});

test("doesn't add a tag while a character is still being chosen", () => {
  type("にほん");
  press("Enter", { isComposing: true });
  expect([chosen(), field().value]).toEqual([[], "にほん"]);
});

test("removes a tag, and goes back to the field", () => {
  type("Thai");
  press("Enter");
  fireEvent.click(screen.getByRole("button", { name: "Remove Thai" }));

  expect(chosen()).toEqual([]);
  expect(document.activeElement).toBe(field());
  expect(screen.getByText("Removed Thai.")).toBeTruthy();
});

test("knows the common tags and people's own, each once", () => {
  const recipe = { id: "1", username: "ada", slug: "", title: "", ingredientNames: [], servings: null, hasMacros: false, tags: ["Zesty", "italian"] };
  const known = knownTags([recipe, { ...recipe, tags: ["zesty", "Airfryer"] }]);

  expect([known[0], known.at(-1)]).toEqual(["African", "Zesty"]);
  expect(known.filter((tag) => /zesty|italian|airfryer/i.test(tag))).toEqual(["Airfryer", "Italian", "Zesty"]);
});
