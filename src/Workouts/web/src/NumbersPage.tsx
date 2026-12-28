import { Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { changeRow, withoutRow } from "@lifesync/shared/rows";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useLoaderData, useNavigate, useParams } from "react-router";
import type { Day } from "./days";
import { addSet, checkNumbers, draftNumbers, mostSets, showWeight, togglePerSet, unitOf, type MovementDraft, type Numbers } from "./numbers";
import { numbersAddress, saveNumbers, weekdays, type Program } from "./program";

/** The sets, reps and weights for one day of the week. A rest day has none. */
export function NumbersPage() {
  const { days, week, numbers, usesKilograms } = useLoaderData<Program>();
  const { weekday } = useParams();
  const index = weekdays.findIndex((_, place) => numbersAddress(place) === `/program/${weekday ?? ""}`);
  const day = days.find(({ id }) => id === week[index]);
  return day ? <NumbersForm key={`${String(index)}-${day.id}`} index={index} day={day} numbers={numbers[index] ?? []} startsInKilograms={usesKilograms} /> : <NotFoundPage />;
}

interface NumbersFormProps {
  /** The place of the day in the week, from 0 for Monday. */
  index: number;
  day: Day;
  numbers: Numbers[];
  startsInKilograms: boolean;
}

function NumbersForm({ index, day, numbers, startsInKilograms }: NumbersFormProps) {
  const [opened] = useState(day); // Stays the version that the numbers are for, even if a newer one is loaded.
  const [usesKilograms, setUsesKilograms] = useState(startsInKilograms);
  const [movements, setMovements] = useState(() => draftNumbers(day, numbers));
  const navigate = useNavigate();
  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "workout day",
    check: () => checkNumbers(movements),
    send: (content) => saveNumbers(index, opened, usesKilograms, content),
    onSaved: () => navigate("/program", { replace: true }), // So that Back doesn't lead to the form.
  });

  return (
    <FormPage heading={`${weekdays[index] ?? ""}: ${opened.title}`} {...page}>
      <p>Fill in what you plan to do. You can leave anything empty. For one number of reps and not a range, only fill in “Reps from”.</p>
      <div className="unit">
        <span aria-live="polite">Weights are in {usesKilograms ? "kilograms" : "pounds"}.</span>
        <button type="button" className="button secondary" onClick={() => { setUsesKilograms(!usesKilograms); }}>Use {usesKilograms ? "pounds" : "kilograms"}</button>
      </div>
      {movements.map((movement) => (
        <MovementFields
          key={movement.key}
          movement={movement}
          usesKilograms={usesKilograms}
          errors={errors}
          onChange={(changed) => { setMovements(changeRow(movements, movement.key, changed)); }}
          onChangeAndFocus={(changed, selector) => { changeAndFocus(() => { setMovements(changeRow(movements, movement.key, changed)); }, selector); }}
        />
      ))}
      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save numbers"}</button>
        <Link to="/program" replace>Cancel</Link>
      </div>
    </FormPage>
  );
}

interface MovementFieldsProps {
  movement: MovementDraft;
  usesKilograms: boolean;
  errors: Partial<Record<string, string>>;
  onChange: (changed: Partial<MovementDraft>) => void;
  /** Also moves focus to where the person will go on. */
  onChangeAndFocus: (changed: Partial<MovementDraft>, selector: string) => void;
}

/** One line for every set. Time, and numbers for each set, only show when someone asks for them. */
function MovementFields({ movement, usesKilograms, errors, onChange, onChangeAndFocus }: MovementFieldsProps) {
  const { key, name, sets, isTimed, isPerSet, targets } = movement;
  const amounts = isTimed
    ? [{ part: "time", label: "time (seconds or 1:30)" }] as const
    : [{ part: "reps", label: "reps from" }, { part: "repsTo", label: "reps to" }] as const;
  return (
    <fieldset className="numbers">
      <legend>{name}</legend>
      {targets.map((target, index) => {
        const number = String(index + 1);
        const label = (what: string) => (isPerSet ? `Set ${number}: ${what}` : what.replace(/^./, (first) => first.toUpperCase()));
        const change = (changes: Partial<typeof target>) => { onChange({ targets: changeRow(targets, target.key, changes) }); };
        return (
          <div key={target.key} className="row">
            {!isPerSet && (
              <Field name={`sets-${key}`} label="Sets" error={errors[`sets-${key}`]}>
                {(attributes) => <input {...attributes} inputMode="numeric" value={sets} onChange={(event) => { onChange({ sets: event.target.value }); }} />}
              </Field>
            )}
            {amounts.map(({ part, label: what }) => (
              <Field key={part} name={`${part}-${target.key}`} label={label(what)} error={errors[`${part}-${target.key}`]}>
                {(attributes) => <input {...attributes} inputMode={isTimed ? "text" : "numeric"} value={target[part]} onChange={(event) => { change({ [part]: event.target.value }); }} />}
              </Field>
            ))}
            <Field name={`weight-${target.key}`} label={label(`weight (${unitOf(usesKilograms)})`)} error={errors[`weight-${target.key}`]}>
              {(attributes) => <input {...attributes} inputMode="decimal" value={showWeight(target, usesKilograms)} onChange={(event) => { change({ weight: event.target.value, inKilograms: usesKilograms }); }} />}
            </Field>
            {isPerSet && targets.length > 1 && (
              <button type="button" className="button secondary" aria-label={`Remove set ${number} of ${name}`} onClick={() => {
                onChangeAndFocus({ targets: withoutRow(targets, target.key) }, `#add-set-${key}`);
              }}>Remove</button>
            )}
          </div>
        );
      })}
      <div className="moves">
        {isPerSet && (
          <button type="button" id={`add-set-${key}`} className="button secondary" aria-label={`Add a set of ${name}`} disabled={targets.length >= mostSets} onClick={() => {
            const added = addSet(movement);
            onChangeAndFocus(added, `[name="${amounts[0].part}-${added.targets.at(-1)?.key ?? ""}"]`);
          }}>Add a set</button>
        )}
        <button type="button" className="button secondary" aria-label={`${isTimed ? "Reps instead of time" : "Time instead of reps"} for ${name}`} onClick={() => { onChange({ isTimed: !isTimed }); }}>{isTimed ? "Reps instead of time" : "Time instead of reps"}</button>
        <button type="button" className="button secondary" aria-label={`${isPerSet ? "Same for every set" : "Different for each set"} of ${name}`} onClick={() => { onChange(togglePerSet(movement)); }}>{isPerSet ? "Same for every set" : "Different for each set"}</button>
      </div>
    </fieldset>
  );
}
