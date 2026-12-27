import { Field } from "@lifesync/shared/Field";
import { useState } from "react";
import { useAddressForm } from "./addressForm";
import { emptySearch, readSearch, writeSearch, type RecipeSearch } from "./recipeSearch";
import { TagField } from "./TagField";
import { addTag } from "./tags";

/** Asks what to look for in the list. Suggests the known tags. */
export function SearchForm({ known }: { known: string[] }) {
  const { draft, setDraft, show: showAddress } = useAddressForm(readSearch);
  const [typedTag, setTypedTag] = useState("");

  const change = (changes: Partial<RecipeSearch>) => { setDraft({ ...draft, ...changes }); };

  const show = (search: RecipeSearch) => {
    setDraft(search);
    setTypedTag("");
    showAddress(writeSearch(search));
  };

  const textField = (name: "title" | "ingredient", label: string) => (
    <Field name={name} label={label} error={undefined}>
      {(attributes) => <input {...attributes} type="search" maxLength={200} value={draft[name]} onChange={(event) => { change({ [name]: event.target.value }); }} />}
    </Field>
  );

  return (
    <form className="search" role="search" aria-label="Your recipes" onSubmit={(event) => { event.preventDefault(); show({ ...draft, tags: addTag(draft.tags, typedTag, known) }); }}>
      <div className="row">
        {textField("title", "Title")}
        {textField("ingredient", "Ingredient")}
      </div>
      <TagField name="tags" label="Tags" tags={draft.tags} typed={typedTag} known={known} onChange={(tags, typed) => { change({ tags }); setTypedTag(typed); }} />
      <div className="actions">
        <button className="button">Search</button>
        <button type="button" className="button secondary" onClick={() => { show(emptySearch); }}>Clear</button>
      </div>
    </form>
  );
}
