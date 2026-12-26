import { useEffect, useState } from "react";
import { Field } from "./Field";
import { describeMeasures, findFoods, hasMacros, weigh, type Food } from "./foods";
import { exactPart, type Draft, type Errors } from "./recipeDraft";
import { SuggestingInput } from "./SuggestingInput";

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

interface FoodFieldsProps {
  ingredient: Draft["ingredients"][number];
  errors: Errors;
  onChange: (food: Draft["ingredients"][number]["food"]) => void;
}

/** Asks which food an ingredient is, and then what it weighs, to calculate macros with. */
export function FoodFields({ ingredient, errors, onChange }: FoodFieldsProps) {
  const [hasFocus, setHasFocus] = useState(false);
  const { key, name, optional, food } = ingredient;
  const { chosen } = food;
  const foods = useFoods(hasFocus && !chosen ? food.search.trim() || name.trim() : "");
  const { amount, unit } = exactPart(ingredient);
  const measures = chosen && weigh(chosen, amount, unit) === null ? describeMeasures(chosen, unit) : "";
  return (
    <div className="row food">
      <Field name={`food-${key}`} label={optional ? "Food (optional)" : "Food"} hint={chosen ? undefined : "Type to search, or press the down arrow for foods like the name."} error={errors[`food-${key}`]}>
        {(attributes) => (
          <div onFocus={() => { setHasFocus(true); }} onBlur={() => { setHasFocus(false); }}>
            <SuggestingInput
              attributes={attributes}
              maxLength={200}
              value={food.search}
              suggest={() => foods?.map((match) => match.name) ?? []}
              browsable
              onType={(search) => { onChange({ ...food, search, chosen: null }); }}
              onPick={(picked) => { onChange({ ...food, search: picked, chosen: foods?.find((match) => match.name === picked) ?? null }); }}
            />
            <span className="facts" aria-live="polite">
              {foods === null && "The foods can't be loaded. Try again in a moment."}
              {foods?.length === 0 && "No foods found. Try other words."}
              {foods && foods.length > 0 && "Pick the closest match."}
            </span>
          </div>
        )}
      </Field>
      {chosen && hasMacros(chosen) && (
        <Field name={`grams-${key}`} label="Total weight (g)" hint={measures && `One weighs, for example: ${measures}`} error={errors[`grams-${key}`]}>
          {(attributes) => <input {...attributes} required inputMode="decimal" maxLength={10} value={food.grams} onChange={(event) => { onChange({ ...food, grams: event.target.value }); }} />}
        </Field>
      )}
    </div>
  );
}
