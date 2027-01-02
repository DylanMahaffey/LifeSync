import { Field } from "@lifesync/shared/Field";
import { SuggestingInput } from "@lifesync/shared/SuggestingInput";
import type { Errors } from "@lifesync/shared/useForm";
import { useEffect, useState } from "react";
import { describeMeasures, findFoods, hasMacros, weigh, type Food } from "./foods";
import { MacroFields } from "./MacroFields";
import { exactPart, newLabel, type Draft } from "./recipeDraft";

const typingPause = 250; // Milliseconds. Long enough to not search for each letter.

/** The foods that match, once the server has answered. Answers to earlier searches are ignored. */
function useFoods(search: string) {
  const [answer, setAnswer] = useState<{ search: string; foods: Food[] | null }>();
  useEffect(() => {
    if (search === "") {
      return;
    }

    let isCurrent = true;
    const timer = setTimeout(() => {
      void findFoods(search).then((foods) => {
        if (isCurrent) {
          setAnswer({ search, foods });
        }
      });
    }, typingPause);
    return () => {
      isCurrent = false;
      clearTimeout(timer);
    };
  }, [search]);
  return answer?.search === search ? answer.foods : undefined;
}

type FoodDraft = Draft["ingredients"][number]["food"];

interface FoodFieldsProps {
  ingredient: Draft["ingredients"][number];
  /** Its place in the recipe, starting at 1. */
  number: number;
  errors: Errors;
  onChange: (changes: Partial<FoodDraft>) => void;
  /** For a change that moves focus, to what the selector finds. */
  onChangeAndFocus: (changes: Partial<FoodDraft>, selector: string) => void;
}

/** Asks which food an ingredient is, or what its label says, and then what it weighs, to calculate macros with. */
export function FoodFields({ ingredient, number, errors, onChange, onChangeAndFocus }: FoodFieldsProps) {
  const { key, food: { chosen, label, grams, isRemembered } } = ingredient;
  const { amount, unit } = exactPart(ingredient);
  const measures = chosen && weigh(chosen, amount, unit) === null ? describeMeasures(chosen, unit) : "";
  const start = `label-${key}-`;
  return (
    <>
      {label && (
        <fieldset className="label">
          <legend>One serving, from {isRemembered ? "the label in your other recipes" : "the food's label"}</legend>
          <div className="row">
            <Field name={`${start}grams`} label="Serving size (g)" error={errors[`${start}grams`]}>
              {(attributes) => <input {...attributes} required inputMode="decimal" maxLength={10} value={label.grams} onChange={(event) => { onChange({ label: { ...label, grams: event.target.value } }); }} />}
            </Field>
            <MacroFields start={start} values={label} errors={errors} onChange={(changes) => { onChange({ label: { ...label, ...changes } }); }} />
          </div>
        </fieldset>
      )}
      <div className="row food">
        {!label && <FoodField ingredient={ingredient} error={errors[`food-${key}`]} onChange={onChange} />}
        {(label ?? (chosen && hasMacros(chosen))) && (
          <Field name={`grams-${key}`} label="Total weight (g)" hint={label ? "Of what goes into the recipe." : measures && `One weighs, for example: ${measures}`} error={errors[`grams-${key}`]}>
            {(attributes) => <input {...attributes} required inputMode="decimal" maxLength={10} value={grams} onChange={(event) => { onChange({ grams: event.target.value }); }} />}
          </Field>
        )}
      </div>
      {label && (
        <button type="button" className="button secondary" aria-label={`Search for a food for ingredient ${String(number)}`} onClick={() => {
          onChangeAndFocus({ label: null }, `[name="food-${key}"]`);
        }}>Search for a food</button>
      )}
      {!label && !chosen && (
        <button type="button" className="button secondary" aria-label={`Copy from its label for ingredient ${String(number)}`} onClick={() => {
          onChangeAndFocus({ search: "", label: newLabel() }, `[name="${start}grams"]`);
        }}>Copy from its label</button>
      )}
    </>
  );
}

interface FoodFieldProps {
  ingredient: Draft["ingredients"][number];
  error: string | undefined;
  onChange: (changes: Partial<FoodDraft>) => void;
}

/** Searches the foods, and picks one. */
function FoodField({ ingredient: { key, name, optional, food: { search, chosen, isRemembered } }, error, onChange }: FoodFieldProps) {
  const [hasFocus, setHasFocus] = useState(false);
  const foods = useFoods(hasFocus && !chosen ? search.trim() || name.trim() : "");
  return (
    <Field name={`food-${key}`} label={optional ? "Food (optional)" : "Food"} hint={isRemembered && chosen ? "Filled in from your other recipes." : chosen ? undefined : "Type to search, or press the down arrow for foods like the name."} error={error}>
      {(attributes) => (
        <div onFocus={() => { setHasFocus(true); }} onBlur={() => { setHasFocus(false); }}>
          <SuggestingInput
            attributes={attributes}
            maxLength={200}
            value={search}
            suggest={() => foods?.map((match) => match.name) ?? []}
            browsable
            onType={(typed) => { onChange({ search: typed, chosen: null }); }}
            onPick={(picked) => { onChange({ search: picked, chosen: foods?.find((match) => match.name === picked) ?? null }); }}
          />
          <span className="facts" aria-live="polite">
            {chosen && !name.trim() && "Also used as the ingredient's name."}
            {foods === null && "The foods can't be loaded. Try again in a moment."}
            {foods?.length === 0 && "No foods found. Try other words, or copy from its label."}
            {foods && foods.length > 0 && "Pick the closest match."}
          </span>
        </div>
      )}
    </Field>
  );
}
