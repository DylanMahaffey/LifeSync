import { Choice, Field } from "@lifesync/shared/Field";
import { useLayoutEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { useAddressForm } from "./addressForm";
import { describeIngredient } from "./amounts";
import { units } from "./recipes";
import { byPeople, describeScale, findScale, readScale, savedAmount, scalableIngredients, writeScale, type ScalableRecipe, type Scale } from "./scaling";

interface Draft {
  by: string;
  amount: string;
  error?: string;
}

interface ScaleFormProps {
  recipe: ScalableRecipe;
  scale: Scale | null;
  /** Tells the page, whose title mentions errors. */
  onErrorChange: (hasError: boolean) => void;
}

/** Asks how much to make, and says which amounts the page is showing. Only a button until someone wants to scale. */
export function ScaleForm({ recipe, scale, onErrorChange }: ScaleFormProps) {
  const saved = (by: string): Draft => ({ by, amount: savedAmount(recipe, by) });
  const { draft, setDraft, show } = useAddressForm<Draft>((address) =>
    readScale(recipe, address) ? { by: address.get("by") ?? "", amount: address.get("amount") ?? "" } : saved(byPeople));
  const [isOpen, setIsOpen] = useState(scale !== null);
  const form = useRef<HTMLFormElement>(null);
  const amountField = useRef<HTMLInputElement>(null);

  // Going back or forward can bring a scale. The form then stays, even after a reset.
  if (scale && !isOpen) {
    setIsOpen(true);
  }

  const { by, amount, error } = draft;

  // A layout effect, so that the title and the error always change together.
  useLayoutEffect(() => { onErrorChange(error !== undefined); }, [error, onErrorChange]);

  if (!isOpen) {
    return (
      <div className="actions">
        <button type="button" className="button secondary" onClick={() => {
          flushSync(() => { setIsOpen(true); });
          form.current?.querySelector("select")?.focus();
        }}>Scale this recipe</button>
      </div>
    );
  }

  const ingredients = scalableIngredients(recipe);
  const choices = Object.fromEntries([
    [byPeople, "Number of people"],
    ...ingredients.map((choice) => [choice.by, describeIngredient(choice.ingredient)]),
  ]) as Record<string, string>;
  const unit = ingredients.find((choice) => choice.by === by)?.ingredient.unit;
  const label = by === byPeople ? "How many people" : `How much you have${unit ? ` (${units[unit][1]})` : ""}`;

  const submit = () => {
    if (findScale(recipe, by, amount)) {
      setDraft({ by, amount });
      show(writeScale(by, amount));
      return;
    }

    setDraft({ by, amount, error: by === byPeople ? "Enter a whole number from 1 to 1000." : "Enter an amount like 2, 1.5 or 1/2." });
    amountField.current?.focus();
  };

  return (
    <>
      <h2 id="scale">Scale this recipe</h2>
      <form ref={form} className="scale" noValidate aria-labelledby="scale" onSubmit={(event) => { event.preventDefault(); submit(); }}>
        <div className="row">
          <Choice name="by" label="Scale by" error={undefined} choices={choices} value={by} onChange={(next) => { setDraft(saved(next)); }} />
          <Field name="amount" label={label} error={error}>
            {(attributes) => <input {...attributes} ref={amountField} required inputMode={by === byPeople ? "numeric" : undefined} maxLength={20} value={amount} onChange={(event) => { setDraft({ ...draft, amount: event.target.value }); }} />}
          </Field>
        </div>
        <div className="actions">
          <button className="button">Scale</button>
          <button type="button" className="button secondary" onClick={() => { setDraft(saved(byPeople)); show(""); }}>Reset</button>
        </div>
      </form>
      <p role="status">
        {error && "Check the amount you entered. "}
        {scale ? `Showing amounts for ${describeScale(recipe, scale)}.` : "Showing the amounts as saved."}
      </p>
      <p className="facts">Cooking times, pan sizes and amounts written in the steps don't scale.</p>
    </>
  );
}
