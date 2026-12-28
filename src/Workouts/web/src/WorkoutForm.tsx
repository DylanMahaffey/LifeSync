import { Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { changeRow, newRow, withoutRow } from "@lifesync/shared/rows";
import { useForm, type Errors } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useNavigate } from "react-router";
import { checkSets, describeSets, suggestSet, type LogDraft } from "./logging";
import { draftSet, mostSets } from "./numbers";
import { TargetFields, TimeButton } from "./TargetFields";
import { weekdayOf, writeDate, type SavedWorkout, type WorkoutContent } from "./workouts";

/** A workout as it is being filled in. */
export interface WorkoutDraft {
  title: string;
  movements: LogDraft[];
}

interface WorkoutFormProps {
  heading: string;
  startDate: string;
  /** What to fill in for each day of the week, from Monday. Null for a rest day. Only one when every date has the same. */
  week: (WorkoutDraft | null)[];
  usesKilograms: boolean;
  cancel: string;
  send: (workout: WorkoutContent) => Promise<Response>;
}

/** A whole workout on one page. Another date shows what the week says for that day, and keeps what was typed for the others. */
export function WorkoutForm({ heading, startDate, week, usesKilograms, cancel, send }: WorkoutFormProps) {
  const [date, setDate] = useState(startDate);
  const [weekday, setWeekday] = useState(() => weekdayOf(startDate));
  const [drafts, setDrafts] = useState(week);
  const navigate = useNavigate();
  const place = week.length === 1 ? 0 : weekday;
  const draft = drafts[place] ?? null;
  const today = writeDate(new Date());

  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "workout",
    check: () => {
      const dateError: Errors = date === "" ? { date: "Enter the date." } : date > today ? { date: "Choose today or an earlier date." }
        : draft ? {} : { date: "Choose a day that has a workout." };
      const checked = checkSets(draft?.movements ?? []);
      if ("errors" in checked || dateError["date"]) {
        return { errors: { ...dateError, ...("errors" in checked && checked.errors) } };
      }

      const movements = checked.content.map((sets, index) => ({ name: draft?.movements[index]?.name ?? "", plan: draft?.movements[index]?.plan ?? { sets: null, targets: [] }, sets }));
      return { content: { date, title: draft?.title ?? "", isFinished: true, movements } };
    },
    send,
    onSaved: (answer) => navigate(`/workouts/${(answer as SavedWorkout).id}`, { replace: true }), // So that Back doesn't lead to the form.
  });

  const change = (key: string, changes: Partial<LogDraft>) => {
    setDrafts(drafts.map((other, index) => (index === place && other ? { ...other, movements: changeRow(other.movements, key, changes) } : other)));
  };

  return (
    <FormPage heading={heading} {...page}>
      <Field name="date" label="Date" error={errors["date"]}>
        {(attributes) => (
          <input {...attributes} type="date" max={today} value={date} onChange={({ target: { value } }) => {
            setDate(value);
            if (value !== "") {
              setWeekday(weekdayOf(value));
            }
          }} />
        )}
      </Field>
      <div role="status">{draft ? <h2>{draft.title}</h2> : <p>That is a rest day in your program. Choose another date.</p>}</div>
      {draft?.movements.map((movement) => (
        <MovementLog
          key={movement.key}
          movement={movement}
          usesKilograms={usesKilograms}
          errors={errors}
          onChange={(changes) => { change(movement.key, changes); }}
          onChangeAndFocus={(changes, selector) => { changeAndFocus(() => { change(movement.key, changes); }, selector); }}
        />
      ))}
      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save workout"}</button>
        <Link to={cancel} replace>Cancel</Link>
      </div>
    </FormPage>
  );
}

interface MovementLogProps {
  movement: LogDraft;
  usesKilograms: boolean;
  errors: Errors;
  onChange: (changes: Partial<LogDraft>) => void;
  /** Also moves focus to where the person will go on. */
  onChangeAndFocus: (changes: Partial<LogDraft>, selector: string) => void;
}

/** What was done for one movement, in words. The fields only show when someone wants to change it, or has to fill it in. */
function MovementLog({ movement, usesKilograms, errors, onChange, onChangeAndFocus }: MovementLogProps) {
  const { key, name, plan, isTimed, isOpen, targets } = movement;
  const checked = checkSets([movement]);
  const sets = "content" in checked ? checked.content.flat() : [];
  const amount = isTimed ? "time" : "reps";
  const skip = () => { onChangeAndFocus({ targets: [], isOpen: false }, `#change-${key}`); };

  if (!isOpen) {
    return (
      <fieldset className="numbers">
        <legend>{name}</legend>
        <p>{describeSets(sets, usesKilograms)}</p>
        <div className="moves">
          <button type="button" id={`change-${key}`} className="button secondary" aria-label={`Change ${name}`} onClick={() => {
            const opened = targets.length > 0 ? targets : [draftSet(suggestSet(plan, []))];
            onChangeAndFocus({ targets: opened, isOpen: true }, `[name="${amount}-${opened[0]?.key ?? ""}"]`);
          }}>Change</button>
          {targets.length > 0 && <button type="button" className="button secondary" aria-label={`Didn't do it: ${name}`} onClick={skip}>Didn't do it</button>}
        </div>
      </fieldset>
    );
  }

  return (
    <fieldset className="numbers">
      <legend>{name}</legend>
      {targets.map((target, index) => (
        <div key={target.key} className="row">
          <TargetFields
            target={target}
            isTimed={isTimed}
            set={`Set ${String(index + 1)}`}
            usesKilograms={usesKilograms}
            errors={errors}
            onChange={(changes) => { onChange({ targets: changeRow(targets, target.key, changes) }); }}
          />
          {targets.length > 1 && (
            <button type="button" className="button secondary" aria-label={`Remove set ${String(index + 1)} of ${name}`} onClick={() => {
              onChangeAndFocus({ targets: withoutRow(targets, target.key) }, `#add-set-${key}`);
            }}>Remove</button>
          )}
        </div>
      ))}
      <div className="moves">
        <button type="button" id={`add-set-${key}`} className="button secondary" aria-label={`Add a set of ${name}`} disabled={targets.length >= mostSets} onClick={() => {
          const added = newRow(targets.at(-1) ?? draftSet(suggestSet(plan, [])));
          onChangeAndFocus({ targets: [...targets, added] }, `[name="${amount}-${added.key}"]`);
        }}>Add a set</button>
        <TimeButton name={name} isTimed={isTimed} onChange={(timed) => { onChange({ isTimed: timed }); }} />
        <button type="button" className="button secondary" aria-label={`Didn't do it: ${name}`} onClick={skip}>Didn't do it</button>
      </div>
    </fieldset>
  );
}
