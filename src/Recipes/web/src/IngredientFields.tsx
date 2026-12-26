import { Choice, Field } from "./Field";
import { FoodFields } from "./FoodFields";
import { amountTypes, type Draft, type Errors } from "./recipeDraft";
import { units } from "./recipes";
import { SuggestingInput } from "./SuggestingInput";
import { hasWords } from "./text";

const unitNames = Object.fromEntries(Object.entries(units).map(([unit, [name]]) => [unit, name])) as Record<keyof typeof units, string>;

type IngredientRow = Draft["ingredients"][number];

interface IngredientFieldsProps {
  ingredient: IngredientRow;
  /** Its place in the recipe, starting at 1. */
  number: number;
  errors: Errors;
  /** The names to suggest. */
  known: string[];
  /** Whether macros are calculated. */
  needsFood: boolean;
  onChange: (changes: Partial<IngredientRow>) => void;
  /** For a change that moves focus, to what the selector finds. */
  onChangeAndFocus: (changes: Partial<IngredientRow>, selector: string) => void;
  onRemove: () => void;
}

/** One ingredient in the recipe form. */
export function IngredientFields({ ingredient, number, errors, known, needsFood, onChange, onChangeAndFocus, onRemove }: IngredientFieldsProps) {
  const { key, allOptions, amountType, amount, unit, amountText, optional, name } = ingredient;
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
              suggest={(typed) => known.filter((other) => hasWords(other, typed.trim()) && other !== typed.trim())}
              onType={(typed) => { onChange({ name: typed }); }}
              onPick={(picked) => { onChange({ name: picked }); }}
            />
          )}
        </Field>
      </div>
      {needsFood && (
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
