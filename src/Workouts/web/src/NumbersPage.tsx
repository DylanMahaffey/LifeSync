import { weekdays } from "@lifesync/shared/dates";
import { Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { changeRow, withoutRow } from "@lifesync/shared/rows";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useLoaderData, useNavigate, useParams } from "react-router";
import type { Day } from "./days";
import { addSet, checkNumbers, draftNumbers, mostSets, togglePerSet, type MovementDraft, type Numbers } from "./numbers";
import { saveNumbers, useWeek, weekAddress } from "./program";
import { SuggestionMark } from "./SuggestionMark";
import { suggestionsFor, type loadSuggestedProgram, type Suggestion } from "./suggestions";
import { TargetFields, TimeButton } from "./TargetFields";

/** The sets, reps and weights for one day of a week. A rest day has none. */
export function NumbersPage() {
  const { program, suggestions } = useLoaderData<typeof loadSuggestedProgram>();
  const shown = useWeek(program);
  const { weekday: name } = useParams();
  const weekday = weekdays.findIndex((each) => each.toLowerCase() === name);
  const planned = shown?.week.days[weekday];
  const day = program.days.find(({ id }) => id === planned?.dayId);
  if (!shown || !planned || !day) {
    return <NotFoundPage />;
  }

  const { week, index } = shown;
  const heading = [weekdays[weekday], program.weeks.length > 1 && ` of week ${String(index + 1)}`, `: ${day.title}`].filter(Boolean).join("");
  return (
    <NumbersForm
      key={`${week.id}-${String(weekday)}-${day.id}`}
      heading={heading}
      day={day}
      numbers={planned.numbers}
      suggestions={suggestionsFor(suggestions, week.id, weekday, day.id)}
      startsInKilograms={program.usesKilograms}
      back={weekAddress(week.id)}
      send={(...content) => saveNumbers(week.id, weekday, ...content)}
    />
  );
}

interface NumbersFormProps {
  heading: string;
  day: Day;
  numbers: Numbers[];
  /** In the order of the movements. */
  suggestions: (Suggestion | null)[];
  startsInKilograms: boolean;
  /** The page of the week. */
  back: string;
  send: (day: Day, usesKilograms: boolean, movements: Numbers[]) => Promise<Response>;
}

function NumbersForm({ heading, day, numbers, suggestions, startsInKilograms, back, send }: NumbersFormProps) {
  const [opened] = useState({ day, suggestions }); // Stays the version that the numbers are for, even if a newer one is loaded.
  const [usesKilograms, setUsesKilograms] = useState(startsInKilograms);
  const [movements, setMovements] = useState(() => draftNumbers(day, numbers));
  const navigate = useNavigate();
  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "workout day",
    check: () => checkNumbers(movements),
    send: (content) => send(opened.day, usesKilograms, content),
    onSaved: () => navigate(back, { replace: true }), // So that Back doesn't lead to the form.
  });

  return (
    <FormPage heading={heading} {...page}>
      <p>Fill in what you plan to do. You can leave anything empty. For one number of reps and not a range, only fill in “Reps from”.</p>
      <div className="unit">
        <span aria-live="polite">Weights are in {usesKilograms ? "kilograms" : "pounds"}.</span>
        <button type="button" className="button secondary" onClick={() => { setUsesKilograms(!usesKilograms); }}>Use {usesKilograms ? "pounds" : "kilograms"}</button>
      </div>
      {movements.map((movement, index) => (
        <MovementFields
          key={movement.key}
          movement={movement}
          suggestion={opened.suggestions[index] ?? null}
          usesKilograms={usesKilograms}
          errors={errors}
          onChange={(changed) => { setMovements(changeRow(movements, movement.key, changed)); }}
          onChangeAndFocus={(changed, selector) => { changeAndFocus(() => { setMovements(changeRow(movements, movement.key, changed)); }, selector); }}
        />
      ))}
      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save numbers"}</button>
        <Link to={back} replace>Cancel</Link>
      </div>
    </FormPage>
  );
}

interface MovementFieldsProps {
  movement: MovementDraft;
  suggestion: Suggestion | null;
  usesKilograms: boolean;
  errors: Partial<Record<string, string>>;
  onChange: (changed: Partial<MovementDraft>) => void;
  /** Also moves focus to where the person will go on. */
  onChangeAndFocus: (changed: Partial<MovementDraft>, selector: string) => void;
}

/** One line for every set. Time, and numbers for each set, only show when someone asks for them. */
function MovementFields({ movement, suggestion, usesKilograms, errors, onChange, onChangeAndFocus }: MovementFieldsProps) {
  const { key, name, sets, isTimed, isPerSet, targets } = movement;
  return (
    <fieldset className="numbers" aria-describedby={suggestion ? `suggestion-${key}` : undefined}>
      <legend>{name}</legend>
      {suggestion && <SuggestionMark id={`suggestion-${key}`} suggestion={suggestion} isTimed={isTimed} />}
      {targets.map((target, index) => {
        const number = String(index + 1);
        return (
          <div key={target.key} className="row">
            {!isPerSet && (
              <Field name={`sets-${key}`} label="Sets" error={errors[`sets-${key}`]}>
                {(attributes) => <input {...attributes} inputMode="numeric" value={sets} onChange={(event) => { onChange({ sets: event.target.value }); }} />}
              </Field>
            )}
            <TargetFields
              target={target}
              isTimed={isTimed}
              hasRange
              set={isPerSet ? `Set ${number}` : undefined}
              usesKilograms={usesKilograms}
              errors={errors}
              onChange={(changes) => { onChange({ targets: changeRow(targets, target.key, changes) }); }}
            />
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
            onChangeAndFocus(added, `[name="${isTimed ? "time" : "reps"}-${added.targets.at(-1)?.key ?? ""}"]`);
          }}>Add a set</button>
        )}
        <TimeButton name={name} isTimed={isTimed} onChange={(timed) => { onChange({ isTimed: timed }); }} />
        <button type="button" className="button secondary" aria-label={`${isPerSet ? "Same for every set" : "Different for each set"} of ${name}`} onClick={() => { onChange(togglePerSet(movement)); }}>{isPerSet ? "Same for every set" : "Different for each set"}</button>
      </div>
    </fieldset>
  );
}
