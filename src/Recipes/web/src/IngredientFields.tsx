import { Choice, Field } from "@lifesync/shared/Field";
import { SuggestingInput } from "@lifesync/shared/SuggestingInput";
import type { Errors } from "@lifesync/shared/useForm";
import { FoodFields } from "./FoodFields";
import { amountTypes, suggestNames, type Draft } from "./recipeDraft";
import { units, type RecipeLink } from "./recipes";

const unitNames = Object.fromEntries(Object.entries(units).map(([unit, [name]]) => [unit, name])) as Record<keyof typeof units, string>;

type IngredientRow = Draft["ingredients"][number];

interface IngredientFieldsProps {
  ingredient: IngredientRow;
  /** Its place in the recipe, starting at 1. */
  number: number;
  errors: Errors;
  /** The names to suggest. */
  known: string[];
  /** The recipes that it can link to. */
  recipes: RecipeLink[];
  /** Whether macros are calculated. */
  needsFood: boolean;
  onChange: (changes: Partial<IngredientRow>) => void;
  /** For a change that moves focus, to what the selector finds. */
  onChangeAndFocus: (changes: Partial<IngredientRow>, selector: string) => void;
  onRemove: () => void;
}

/** What someone needs to know to count the servings of a linked recipe. */
const describeServings = ({ servings, hasMacros }: RecipeLink) =>
  hasMacros ? `The whole recipe serves ${String(servings)}.` : "That recipe has no macros yet. Add them there too, or this recipe won't have any.";

/** One ingredient in the recipe form. */
export function IngredientFields({ ingredient, number, errors, known, recipes, needsFood, onChange, onChangeAndFocus, onRemove }: IngredientFieldsProps) {
  const { key, allOptions, amountType, amount, unit, amountText, optional, name, linked, linkedServings } = ingredient;
  const suggestions = suggestNames(ingredient, known, recipes);
  return (
    <fieldset>
      <legend>Ingredient {number}</legend>
      <div className="row">
        {allOptions && <Choice name={`amountType-${key}`} label="Amount type" error={undefined} choices={amountTypes} value={amountType} onChange={(value) => { onChange({ amountType: value }); }} />}
        {amountType === "exact" && (
          <>
            <Field name={`amount-${key}`} label="Amount" error={errors[`amount-${key}`]}>
              {(attributes) => <input {...attributes} maxLength={20} value={amount} onChange={(event) => { onChange({ amount: event.target.value }); }} />}
            </Field>
            <Choice name={`unit-${key}`} label="Unit" error={undefined} choices={{ "": "None", ...unitNames }} value={unit} onChange={(value) => { onChange({ unit: value }); }} />
          </>
        )}
        {amountType === "described" && (
          <Field name={`amountText-${key}`} label="Amount in words" error={errors[`amountText-${key}`]}>
            {(attributes) => <input {...attributes} required maxLength={100} value={amountText} onChange={(event) => { onChange({ amountText: event.target.value }); }} />}
          </Field>
        )}
        <Field name={`name-${key}`} label="Name" error={errors[`name-${key}`]}>
          {(attributes) => (
            <SuggestingInput
              attributes={attributes}
              maxLength={200}
              value={name}
              suggest={() => suggestions.map(({ text }) => text)}
              onType={(typed) => { onChange({ name: typed, linked: typed.trim() ? linked : null }); }}
              onPick={(text) => {
                const picked = suggestions.find((suggestion) => suggestion.text === text);
                onChange({ name: picked?.name ?? text, linked: picked?.linked ?? null });
              }}
            />
          )}
        </Field>
      </div>
      <div className={linked ? "row linked" : "row"}>
        <span className="facts" aria-live="polite">{linked && `Links to your recipe ${linked.title}`}</span>
        {linked && (
          <button type="button" className="button secondary" aria-label={`Remove link from ingredient ${String(number)}`} onClick={() => {
            onChangeAndFocus({ linked: null }, `[name="name-${key}"]`);
          }}>Remove link</button>
        )}
      </div>
      {needsFood && linked && (
        <Field name={`servings-${key}`} label={`Servings of ${linked.title}${optional ? " (optional)" : ""}`} hint={describeServings(linked)} error={errors[`servings-${key}`]}>
          {(attributes) => <input {...attributes} className="short" required={!optional} maxLength={20} value={linkedServings} onChange={(event) => { onChange({ linkedServings: event.target.value }); }} />}
        </Field>
      )}
      {needsFood && !linked && (
        <FoodFields
          ingredient={ingredient}
          number={number}
          errors={errors}
          onChange={(changes) => { onChange({ food: { ...ingredient.food, ...changes } }); }}
          onChangeAndFocus={(changes, selector) => { onChangeAndFocus({ food: { ...ingredient.food, ...changes } }, selector); }}
        />
      )}
      <div className="row">
        {allOptions ? (
          <label className="check">
            <input type="checkbox" checked={optional} onChange={(event) => { onChange({ optional: event.target.checked }); }} />
            Optional
          </label>
        ) : (
          <button type="button" className="button secondary" aria-label={`More options for ingredient ${String(number)}`} onClick={() => {
            onChangeAndFocus({ allOptions: true }, `[name="amountType-${key}"]`);
          }}>More options</button>
        )}
        <button type="button" className="button secondary" aria-label={`Remove ingredient ${String(number)}`} onClick={onRemove}>Remove</button>
      </div>
    </fieldset>
  );
}
