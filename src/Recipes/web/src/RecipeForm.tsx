import { Choice, Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { useNewId } from "@lifesync/shared/ids";
import { changeRow, withoutRow } from "@lifesync/shared/rows";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useNavigate } from "react-router";
import { IngredientFields } from "./IngredientFields";
import { MacroFields } from "./MacroFields";
import { changeIngredient, checkDraft, draftOf, macroSources, newDraft, newIngredient, newStep, recallFood, type Draft } from "./recipeDraft";
import { addRecipe, editRecipe, recipeAddress, useSuggestions, type Recipe, type RecipeAddress } from "./recipes";
import { TagField } from "./TagField";

const mostRows = 100;

interface RecipeFormProps {
  heading: string;
  /** The recipe to edit. Leave out to add a new one. */
  saved?: Recipe;
}

export function RecipeForm({ heading, saved }: RecipeFormProps) {
  const [opened] = useState(saved); // Stays the version that is being edited, even if a newer one is loaded.
  const [draft, setDraft] = useState(() => (opened ? draftOf(opened) : newDraft()));
  const getId = useNewId();
  const navigate = useNavigate();
  const known = useSuggestions();
  const linkable = known.recipes.filter(({ id }) => id !== opened?.id);
  const { macroSource, macros } = draft;
  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "recipe",
    check: () => checkDraft(draft, known.tags),
    send: (recipe) => (opened ? editRecipe(opened, recipe) : addRecipe(getId(), recipe)),
    onSaved: (saved) => navigate(recipeAddress(saved as RecipeAddress), { replace: true }), // So that Back doesn't lead to an empty form.
  });

  const change = (changes: Partial<Draft>) => { setDraft({ ...draft, ...changes }); };

  const calculate = () => { change({ macroSource: "calculated", ingredients: draft.ingredients.map((row) => recallFood(row, known.used)) }); };

  return (
    <FormPage heading={heading} {...page}>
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
            onRemove={() => { changeAndFocus(() => { change({ ingredients: withoutRow(draft.ingredients, key) }); }, "#add-ingredient"); }}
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
              changeAndFocus(() => { change({ steps: withoutRow(draft.steps, key) }); }, "#add-step");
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
    </FormPage>
  );
}
