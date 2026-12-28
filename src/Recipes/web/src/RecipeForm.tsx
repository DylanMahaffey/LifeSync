import { Choice, Field } from "@lifesync/shared/Field";
import { Page } from "@lifesync/shared/Page";
import { readReasons } from "@lifesync/shared/server";
import { useRef, useState, type SubmitEvent } from "react";
import { flushSync } from "react-dom";
import { Link, useNavigate } from "react-router";
import { IngredientFields } from "./IngredientFields";
import { MacroFields } from "./MacroFields";
import { changeIngredient, checkDraft, draftOf, macroSources, newDraft, newIngredient, newStep, recallFood, type Draft, type Errors } from "./recipeDraft";
import { recipeAddress, saveRecipe, useSuggestions, type Recipe, type RecipeAddress, type RecipeContent } from "./recipes";
import { TagField } from "./TagField";

const mostRows = 100;

/** Returns the address of the saved recipe, or what went wrong. */
async function save(recipe: RecipeContent, opened?: Recipe) {
  try {
    const response = await saveRecipe(recipe, opened);
    if (response.ok) {
      return { address: recipeAddress((await response.json()) as RecipeAddress) };
    }

    if (response.status === 409) {
      return "This recipe was changed somewhere else after you opened it, so your changes weren't saved. Open the recipe in another tab to see the newer version, and make your changes there.";
    }

    if (response.status === 404) {
      return "This recipe has been deleted, so your changes can't be saved.";
    }

    if (response.status === 401) {
      return "You've been signed out. Sign in again in another tab, then save the recipe here.";
    }

    const reasons = response.status === 400 ? await readReasons(response) : [];
    return `The recipe wasn't saved. ${reasons.length > 0 ? reasons.join(" ") : "Try again in a moment."}`;
  } catch {
    return "The recipe wasn't saved, because the server can't be reached. Check your connection and try again.";
  }
}

interface RecipeFormProps {
  heading: string;
  /** The recipe to edit. Leave out to add a new one. */
  saved?: Recipe;
}

export function RecipeForm({ heading, saved }: RecipeFormProps) {
  const [opened] = useState(saved); // Stays the version that is being edited, even if a newer one is loaded.
  const [draft, setDraft] = useState(() => (opened ? draftOf(opened) : newDraft()));
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState("");
  const [saving, setSaving] = useState(false);
  const form = useRef<HTMLFormElement>(null);
  const navigate = useNavigate();
  const known = useSuggestions();
  const linkable = known.recipes.filter(({ id }) => id !== opened?.id);
  const { macroSource, macros } = draft;

  const change = (changes: Partial<Draft>) => { setDraft({ ...draft, ...changes }); };

  const calculate = () => { change({ macroSource: "calculated", ingredients: draft.ingredients.map((row) => recallFood(row, known.used)) }); };

  /** Makes a change, then moves focus to where the person will go on. */
  const changeAndFocus = (update: () => void, selector: string) => {
    flushSync(update);
    form.current?.querySelector<HTMLElement>(selector)?.focus();
  };

  const submit = async (event: SubmitEvent) => {
    event.preventDefault();
    const checked = checkDraft(draft, known.tags);
    if ("errors" in checked) {
      changeAndFocus(() => { setFailure(""); setErrors(checked.errors); }, "[aria-invalid]");
      return;
    }

    setErrors({});
    setFailure("");
    setSaving(true);
    const result = await save(checked.recipe, opened);
    if (typeof result === "string") {
      changeAndFocus(() => { setFailure(result); setSaving(false); }, "[role=alert]");
    } else {
      await navigate(result.address, { replace: true }); // So that Back doesn't lead to an empty form.
    }
  };

  /** Changes one row of a list. */
  const changeRow = <T extends { key: string }>(rows: T[], key: string, changes: Partial<T>) =>
    rows.map((row) => (row.key === key ? { ...row, ...changes } : row));

  const without = <T extends { key: string }>(rows: T[], key: string) => rows.filter((row) => row.key !== key);

  return (
    <Page heading={heading} hasErrors={failure !== "" || Object.keys(errors).length > 0}>
      <form ref={form} className="recipe" noValidate onSubmit={(event) => { void submit(event); }}>
        {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
        <Field name="title" label="Title" error={errors["title"]}>
          {(attributes) => (
            <input {...attributes} required maxLength={200} value={draft.title} onChange={(event) => { change({ title: event.target.value }); }} />
          )}
        </Field>
        {draft.hasDescription ? (
          <Field name="description" label="Description (optional)" error={undefined}>
            {(attributes) => (
              <textarea {...attributes} rows={3} maxLength={2000} value={draft.description} onChange={(event) => { change({ description: event.target.value }); }} />
            )}
          </Field>
        ) : (
          <button type="button" className="button secondary" onClick={() => {
            changeAndFocus(() => { change({ hasDescription: true }); }, "[name=description]");
          }}>Add a description</button>
        )}
        <TagField name="tags" label="Tags (optional)" hint="Pick a suggestion or type your own, then press Enter." error={errors["tags"]} tags={draft.tags} typed={draft.typedTag} known={known.tags} onChange={(tags, typedTag) => { change({ tags, typedTag }); }} />
        <Field name="servings" label={macroSource ? "Servings" : "Servings (optional)"} error={errors["servings"]}>
          {(attributes) => (
            <input {...attributes} className="short" required={macroSource !== null} inputMode="numeric" value={draft.servings} onChange={(event) => { change({ servings: event.target.value }); }} />
          )}
        </Field>
        {macroSource ? (
          <fieldset className="macros">
            <legend>Macros per serving</legend>
            <Choice name="macroSource" label="Where they come from" hint={macroSource === "calculated" ? "Each ingredient below needs a food and a weight, or servings if it links to a recipe. Optional ones can go without." : undefined} error={errors["macroSource"]} choices={macroSources} value={macroSource} onChange={(value) => { if (value === "calculated") { calculate(); } else { change({ macroSource: value }); } }} />
            {macroSource === "typed" && (
              <div className="row">
                <MacroFields values={macros} errors={errors} onChange={(changes) => { change({ macros: { ...macros, ...changes } }); }} />
              </div>
            )}
            <button type="button" className="button secondary" onClick={() => {
              changeAndFocus(() => { change({ macroSource: null, macros: newDraft().macros }); }, "#add-macros");
            }}>Remove macros</button>
          </fieldset>
        ) : (
          <button type="button" id="add-macros" className="button secondary" onClick={() => {
            changeAndFocus(calculate, "[name=macroSource]");
          }}>Add macros</button>
        )}

        <h2>Ingredients</h2>
        {draft.ingredients.map((ingredient, index) => {
          const { key } = ingredient;
          const update = (changes: Partial<typeof ingredient>) => { change({ ingredients: changeRow(draft.ingredients, key, changeIngredient(ingredient, changes, known.used)) }); };
          return (
            <IngredientFields
              key={key}
              ingredient={ingredient}
              number={index + 1}
              errors={errors}
              known={known.ingredients}
              recipes={linkable}
              needsFood={macroSource === "calculated"}
              onChange={update}
              onChangeAndFocus={(changes, selector) => { changeAndFocus(() => { update(changes); }, selector); }}
              onRemove={() => { changeAndFocus(() => { change({ ingredients: without(draft.ingredients, key) }); }, "#add-ingredient"); }}
            />
          );
        })}
        <button type="button" id="add-ingredient" className="button secondary" disabled={draft.ingredients.length >= mostRows} onClick={() => {
          const added = newIngredient();
          changeAndFocus(() => { change({ ingredients: [...draft.ingredients, added] }); }, `[name="amount-${added.key}"]`);
        }}>Add an ingredient</button>

        <h2>Steps</h2>
        {draft.steps.map(({ key, text }, index) => {
          const number = String(index + 1);
          return (
            <div key={key} className="row step">
              <Field name={`step-${key}`} label={`Step ${number}`} error={undefined}>
                {(attributes) => (
                  <textarea {...attributes} rows={2} maxLength={2000} value={text} onChange={(event) => { change({ steps: changeRow(draft.steps, key, { text: event.target.value }) }); }} />
                )}
              </Field>
              <button type="button" className="button secondary" aria-label={`Remove step ${number}`} onClick={() => {
                changeAndFocus(() => { change({ steps: without(draft.steps, key) }); }, "#add-step");
              }}>Remove</button>
            </div>
          );
        })}
        <button type="button" id="add-step" className="button secondary" disabled={draft.steps.length >= mostRows} onClick={() => {
          const added = newStep();
          changeAndFocus(() => { change({ steps: [...draft.steps, added] }); }, `[name="step-${added.key}"]`);
        }}>Add a step</button>

        <div className="actions">
          <button className="button" disabled={saving}>{saving ? "Saving…" : "Save recipe"}</button>
          {opened && <Link to={recipeAddress(opened)} replace>Cancel</Link>}
        </div>
      </form>
    </Page>
  );
}
