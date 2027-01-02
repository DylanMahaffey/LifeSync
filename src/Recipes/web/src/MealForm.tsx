import { useToday } from "@lifesync/shared/dates";
import { Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { SuggestingInput } from "@lifesync/shared/SuggestingInput";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useNavigate } from "react-router";
import { longestName, suggestRecipes, weekAddress, type Meal, type MealContent } from "./meals";
import { useSuggestions } from "./recipes";

interface MealFormProps {
  heading: string;
  date: string;
  /** The meal that is being changed. Leave out to add one. */
  saved?: Meal;
  send: (meal: MealContent) => Promise<Response>;
}

/** Asks what the meal is. The time only shows for people who want one. */
export function MealForm({ heading, date, saved, send }: MealFormProps) {
  const { recipes } = useSuggestions();
  const navigate = useNavigate();
  const week = weekAddress(date, useToday());
  const [draft, setDraft] = useState({
    name: saved?.name ?? "",
    recipeId: saved?.recipe?.id ?? null,
    time: saved?.time?.slice(0, 5) ?? null, // Without the seconds.
  });
  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "meal",
    check: () => {
      const name = draft.name.trim();
      const problems = {
        ...(name === "" && { name: "Enter what the meal is." }),
        ...(draft.time === "" && { time: "Enter the whole time, or remove it." }),
      };
      return Object.keys(problems).length > 0 ? { errors: problems } : { content: { ...draft, name } };
    },
    send,
    onSaved: () => navigate(week, { replace: true }), // So that Back doesn't lead to the form.
  });

  return (
    <FormPage heading={heading} {...page}>
      <Field name="name" label="Meal" hint="Pick one of your recipes, or type anything, such as leftovers." error={errors["name"]}>
        {(attributes) => (
          <SuggestingInput
            attributes={attributes}
            required
            maxLength={longestName}
            value={draft.name}
            browsable
            suggest={(typed) => suggestRecipes(typed, recipes).map(({ text }) => text)}
            onType={(name) => { setDraft({ ...draft, name, recipeId: null }); }}
            onPick={(text) => {
              const picked = suggestRecipes(draft.name, recipes).find((suggestion) => suggestion.text === text);
              setDraft({ ...draft, name: picked?.recipe.title ?? text, recipeId: picked?.recipe.id ?? null });
            }}
          />
        )}
      </Field>
      <p className="facts linked" aria-live="polite">{draft.recipeId !== null && "Links to your recipe"}</p>
      {draft.time === null ? (
        <button type="button" id="add-time" className="button secondary" onClick={() => {
          changeAndFocus(() => { setDraft({ ...draft, time: "" }); }, "[name=time]");
        }}>Add a time</button>
      ) : (
        <div className="row time">
          <Field name="time" label="Time" error={errors["time"]}>
            {(attributes) => <input {...attributes} type="time" required value={draft.time ?? ""} onChange={(event) => { setDraft({ ...draft, time: event.target.value }); }} />}
          </Field>
          <button type="button" className="button secondary" onClick={() => {
            changeAndFocus(() => { setDraft({ ...draft, time: null }); }, "#add-time");
          }}>Remove time</button>
        </div>
      )}
      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save meal"}</button>
        {saved && <Link to={`/meals/${saved.id}/delete`}>Delete meal</Link>}
        <Link to={week} replace>Cancel</Link>
      </div>
    </FormPage>
  );
}
