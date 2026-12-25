import { useState } from "react";
import { useLocation, useNavigate } from "react-router";
import { Choice, Field } from "./Field";
import { cuisines } from "./recipes";
import { emptySearch, readSearch, searchMethods, searchTastes, writeSearch, type RecipeSearch } from "./recipeSearch";

/** Puts a search in the page's address, so that it is still there after a reload or going back. */
export function SearchForm() {
  const { search: address } = useLocation();
  const [shownAddress, setShownAddress] = useState(address);
  const [draft, setDraft] = useState(() => readSearch(new URLSearchParams(address)));
  const navigate = useNavigate();

  // Going back changes the address, so the form has to follow it.
  if (shownAddress !== address) {
    setShownAddress(address);
    setDraft(readSearch(new URLSearchParams(address)));
  }

  const change = (changes: Partial<RecipeSearch>) => { setDraft({ ...draft, ...changes }); };

  const show = (search: RecipeSearch) => {
    setDraft(search);
    const next = writeSearch(search);
    void navigate({ search: next }, { replace: next === address }); // Searching twice doesn't need two steps back.
  };

  const textField = (name: "title" | "ingredient", label: string) => (
    <Field name={name} label={label} error={undefined}>
      {(attributes) => <input {...attributes} type="search" maxLength={200} value={draft[name]} onChange={(event) => { change({ [name]: event.target.value }); }} />}
    </Field>
  );

  return (
    <form className="search" role="search" aria-label="Your recipes" onSubmit={(event) => { event.preventDefault(); show(draft); }}>
      <div className="row">
        {textField("title", "Title")}
        {textField("ingredient", "Ingredient")}
      </div>
      <div className="row">
        <Choice name="taste" label="Sweet or savory" error={undefined} choices={{ "": "Any", ...searchTastes }} value={draft.taste} onChange={(taste) => { change({ taste }); }} />
        <Choice name="method" label="Cooking or baking" error={undefined} choices={{ "": "Any", ...searchMethods }} value={draft.method} onChange={(method) => { change({ method }); }} />
        <Choice name="cuisine" label="Cuisine" error={undefined} choices={{ "": "Any", ...cuisines }} value={draft.cuisine} onChange={(cuisine) => { change({ cuisine }); }} />
      </div>
      <div className="actions">
        <button className="button">Search</button>
        <button type="button" className="button secondary" onClick={() => { show(emptySearch); }}>Clear</button>
      </div>
    </form>
  );
}
