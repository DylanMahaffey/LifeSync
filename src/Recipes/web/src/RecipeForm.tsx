import { useRef, useState, type SubmitEvent } from "react";
import { flushSync } from "react-dom";
import { Link, useNavigate } from "react-router";
import { Choice, Field } from "./Field";
import { isGrams, macroKeys, macroNames } from "./macros";
import { Page } from "./Page";
import { amountTypes, checkDraft, draftOf, newDraft, newIngredient, newMacros, newStep, type Draft, type Errors } from "./recipeDraft";
import { recipeAddress, saveRecipe, units, useSuggestions, type Recipe, type RecipeAddress, type RecipeContent } from "./recipes";
import { SuggestingInput } from "./SuggestingInput";
import { TagField } from "./TagField";
import { hasWords } from "./text";

const mostRows = 100;
const unitNames = Object.fromEntries(Object.entries(units).map(([unit, [name]]) => [unit, name])) as Record<keyof typeof units, string>;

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

    return response.status === 401
      ? "You've been signed out. Sign in again in another tab, then save the recipe here."
      : "The recipe wasn't saved. Try again in a moment.";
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
  const { macros } = draft;

  const change = (changes: Partial<Draft>) => { setDraft({ ...draft, ...changes }); };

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
        <Field name="servings" label={macros ? "Servings" : "Servings (optional)"} error={errors["servings"]}>
          {(attributes) => (
            <input {...attributes} className="short" required={macros !== null} inputMode="numeric" value={draft.servings} onChange={(event) => { change({ servings: event.target.value }); }} />
          )}
        </Field>
        {macros ? (
          <fieldset className="macros">
            <legend>Macros per serving</legend>
            <div className="row">
              {macroKeys.map((macro) => (
                <Field key={macro} name={macro} label={isGrams(macro) ? `${macroNames[macro]} (g)` : macroNames[macro]} error={errors[macro]}>
                  {(attributes) => (
                    <input {...attributes} required inputMode="decimal" maxLength={10} value={macros[macro]} onChange={(event) => { change({ macros: { ...macros, [macro]: event.target.value } }); }} />
                  )}
                </Field>
              ))}
            </div>
            <button type="button" className="button secondary" onClick={() => {
              changeAndFocus(() => { change({ macros: null }); }, "#add-macros");
            }}>Remove macros</button>
          </fieldset>
        ) : (
          <button type="button" id="add-macros" className="button secondary" onClick={() => {
            changeAndFocus(() => { change({ macros: newMacros() }); }, "[name=calories]");
          }}>Add macros</button>
        )}

        <h2>Ingredients</h2>
        {draft.ingredients.map(({ key, allOptions, amountType, amount, unit, amountText, optional, name }, index) => {
          const number = String(index + 1);
          const update = (changes: Partial<Draft["ingredients"][number]>) => { change({ ingredients: changeRow(draft.ingredients, key, changes) }); };
          return (
            <fieldset key={key}>
              <legend>Ingredient {number}</legend>
              <div className="row">
                {allOptions && <Choice name={`amountType-${key}`} label="Amount type" error={undefined} choices={amountTypes} value={amountType} onChange={(value) => { update({ amountType: value }); }} />}
                {amountType === "exact" && (
                  <>
                    <Field name={`amount-${key}`} label="Amount" error={errors[`amount-${key}`]}>
                      {(attributes) => <input {...attributes} maxLength={20} value={amount} onChange={(event) => { update({ amount: event.target.value }); }} />}
                    </Field>
                    <Choice name={`unit-${key}`} label="Unit" error={undefined} choices={{ "": "None", ...unitNames }} value={unit} onChange={(value) => { update({ unit: value }); }} />
                  </>
                )}
                {amountType === "described" && (
                  <Field name={`amountText-${key}`} label="Amount in words" error={errors[`amountText-${key}`]}>
                    {(attributes) => <input {...attributes} required maxLength={100} value={amountText} onChange={(event) => { update({ amountText: event.target.value }); }} />}
                  </Field>
                )}
                <Field name={`name-${key}`} label="Name" error={errors[`name-${key}`]}>
                  {(attributes) => (
                    <SuggestingInput
                      attributes={attributes}
                      maxLength={200}
                      value={name}
                      suggest={(typed) => known.ingredients.filter((ingredient) => hasWords(ingredient, typed.trim()) && ingredient !== typed.trim())}
                      onType={(typed) => { update({ name: typed }); }}
                      onPick={(ingredient) => { update({ name: ingredient }); }}
                    />
                  )}
                </Field>
              </div>
              <div className="row">
                {allOptions ? (
                  <label className="check">
                    <input type="checkbox" checked={optional} onChange={(event) => { update({ optional: event.target.checked }); }} />
                    Optional
                  </label>
                ) : (
                  <button type="button" className="button secondary" aria-label={`More options for ingredient ${number}`} onClick={() => {
                    changeAndFocus(() => { update({ allOptions: true }); }, `[name="amountType-${key}"]`);
                  }}>More options</button>
                )}
                <button type="button" className="button secondary" aria-label={`Remove ingredient ${number}`} onClick={() => {
                  changeAndFocus(() => { change({ ingredients: without(draft.ingredients, key) }); }, "#add-ingredient");
                }}>Remove</button>
              </div>
            </fieldset>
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
