import { writeDate } from "@lifesync/shared/dates";
import { Choice, Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { changeRow, newRow, withoutRow } from "@lifesync/shared/rows";
import { useForm, type Errors } from "@lifesync/shared/useForm";
import { useState, type ReactNode } from "react";
import { Link, useNavigate } from "react-router";
import { checkDate, firstDate } from "./dates";
import { mostMovements } from "./days";
import { checkSets, describeSets, draftNew, draftSwap, suggestSet, type LogDraft } from "./logging";
import { MovementField } from "./MovementField";
import { draftSet, mostSets } from "./numbers";
import { TargetFields, TimeButton } from "./TargetFields";
import type { SavedWorkout, WorkoutContent, WorkoutDraft } from "./workouts";

/** What is different on a page that asks about one day, and then goes on by itself. */
interface OneDay {
  /** Shows instead of the field for the date and the link to cancel. Hears whether the workout is being saved. */
  intro: (saving: boolean) => ReactNode;
  /** Whether the intro says that something went wrong. */
  hasFailed: boolean;
  /** Whether the intro is doing something, so that the workout can't be saved at the same time. */
  isBusy: boolean;
  /** Comes instead of the page of the workout. */
  onSaved: () => void | Promise<void>;
}

interface WorkoutFormProps {
  heading: string;
  startDate: string;
  /** What to fill in for each workout. */
  workouts: Record<string, WorkoutDraft>;
  /** The key of the workout to start with on a date. There is no such workout when the program has none. */
  findKey: (date: string) => string;
  /** The workouts to choose from, instead of that one. */
  choices?: Record<string, string> | undefined;
  usesKilograms: boolean;
  cancel?: string;
  oneDay?: OneDay;
  send: (workout: WorkoutContent) => Promise<Response>;
}

/** A whole workout on one page. Another date or choice shows that workout, and keeps what was typed for the others. */
export function WorkoutForm({ heading, startDate, workouts, findKey, choices, usesKilograms, cancel = "/", oneDay, send }: WorkoutFormProps) {
  const [date, setDate] = useState(startDate);
  const [plannedKey, setPlannedKey] = useState(() => findKey(startDate));
  const [chosen, setChosen] = useState("");
  const [isChoosing, setIsChoosing] = useState(false);
  const [drafts, setDrafts] = useState(workouts);
  const navigate = useNavigate();
  const planned = drafts[plannedKey];
  const place = chosen || plannedKey;
  const draft = drafts[place];
  const movements = draft?.movements ?? [];
  const today = writeDate(new Date());

  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "workout",
    check: () => {
      const dateProblem = checkDate(date, today);
      const nameErrors: Errors = Object.fromEntries(movements.filter(({ name }) => name.trim() === "").map(({ key }) => [`movement-${key}`, "Enter a movement."]));
      const checked = checkSets(movements);
      const problems = { ...(dateProblem !== null && { date: dateProblem }), ...(!draft && { workout: "Choose a workout." }), ...nameErrors, ...("errors" in checked && checked.errors) };
      if (!draft || "errors" in checked || Object.keys(problems).length > 0) {
        return { errors: problems };
      }

      const logged = movements.map(({ name, plan }, index) => ({ name: name.trim(), plan, sets: checked.content[index] ?? [] }));
      return { content: { date, title: draft.title, isFinished: true, movements: logged } };
    },
    send,
    onSaved: (answer) => oneDay ? oneDay.onSaved() : navigate(`/workouts/${(answer as SavedWorkout).id}`, { replace: true }), // So that Back doesn't lead to the form.
  });

  const changeMovements = (changed: LogDraft[]) => {
    if (draft) {
      setDrafts({ ...drafts, [place]: { ...draft, movements: changed } });
    }
  };
  const change = (key: string, changes: Partial<LogDraft>) => { changeMovements(changeRow(movements, key, changes)); };

  return (
    <FormPage heading={heading} {...page} hasErrors={page.hasErrors || oneDay?.hasFailed === true}>
      {oneDay ? oneDay.intro(saving) : (
        <Field name="date" label="Date" error={errors["date"]}>
          {(attributes) => (
            <input {...attributes} type="date" min={firstDate} max={today} value={date} onChange={({ target: { value } }) => {
              setDate(value);
              if (value !== "") {
                setPlannedKey(findKey(value));
              }
            }} />
          )}
        </Field>
      )}
      {choices && (isChoosing || chosen !== "" || !planned ? (
        <Choice name="workout" label="Workout" required error={errors["workout"]} value={chosen} choices={{ "": planned ? `${planned.title}, as planned` : "Choose a workout", ...choices }} onChange={(choice) => {
          setIsChoosing(true); // So that the list stays, whatever is chosen.
          setChosen(choice);
        }} />
      ) : (
        <button type="button" className="button secondary" onClick={() => { changeAndFocus(() => { setIsChoosing(true); }, "[name=workout]"); }}>Choose another workout</button>
      ))}
      <div role="status">{draft ? <h2>{draft.title}</h2> : <p>No workout is planned on that day.</p>}</div>
      {movements.map((movement) => (
        <MovementLog
          key={movement.key}
          movement={movement}
          usesKilograms={usesKilograms}
          errors={errors}
          onChange={(changes) => { change(movement.key, changes); }}
          onChangeAndFocus={(changes, selector) => { changeAndFocus(() => { change(movement.key, changes); }, selector); }}
          onSwap={() => { changeAndFocus(() => { change(movement.key, draftSwap(movement, !choices)); }, `[name="movement-${movement.key}"]`); }}
          onRemove={() => { changeAndFocus(() => { changeMovements(withoutRow(movements, movement.key)); }, "#add-movement"); }}
        />
      ))}
      {draft && (
        <button type="button" id="add-movement" className="button secondary" disabled={movements.length >= mostMovements} onClick={() => {
          const added = draftNew();
          changeAndFocus(() => { changeMovements([...movements, added]); }, `[name="movement-${added.key}"]`);
        }}>Add a movement</button>
      )}
      <div className="actions">
        <button className="button" disabled={saving || oneDay?.isBusy}>{saving ? "Saving…" : "Save workout"}</button>
        {!oneDay && <Link to={cancel} replace>Cancel</Link>}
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
  onSwap: () => void;
  onRemove: () => void;
}

/** What was done for one movement, in words. The fields only show when someone wants to change it, or has to fill it in. */
function MovementLog({ movement, usesKilograms, errors, onChange, onChangeAndFocus, onSwap, onRemove }: MovementLogProps) {
  const { key, plan, isTimed, isOpen, isNew, before, targets } = movement;
  const name = movement.name.trim() || "the new movement";
  const checked = checkSets([movement]);
  const sets = "content" in checked ? checked.content.flat() : [];
  const amount = isTimed ? "time" : "reps";
  const skip = () => { onChangeAndFocus({ targets: [], isOpen: false }, `#change-${key}`); };
  const legend = <legend>{name.replace(/^./, (first) => first.toUpperCase())}</legend>;
  const nameField = (isNew || before) && (
    <MovementField
      movement={movement}
      label={before ? `Movement instead of ${before.name}` : "Movement"}
      errors={errors}
      onChange={(typed) => { onChange({ name: typed }); }}
      onEnter={() => { onChangeAndFocus({}, isOpen ? `[name="${amount}-${targets[0]?.key ?? ""}"]` : `#change-${key}`); }}
    />
  );
  const swapButton = before ? (
    <button type="button" className="button secondary" onClick={() => { onChangeAndFocus(before, `#swap-${key}`); }}>Keep {before.name}</button>
  ) : isNew ? (
    <button type="button" className="button secondary" aria-label={`Remove ${name}`} onClick={onRemove}>Remove</button>
  ) : <button type="button" id={`swap-${key}`} className="button secondary" aria-label={`Swap ${name}`} onClick={onSwap}>Swap</button>;

  if (!isOpen) {
    return (
      <fieldset className="numbers">
        {legend}
        {nameField}
        <p>{describeSets(sets, usesKilograms)}</p>
        <div className="moves">
          <button type="button" id={`change-${key}`} className="button secondary" aria-label={`Change ${name}`} onClick={() => {
            const opened = targets.length > 0 ? targets : [draftSet(suggestSet(plan, []))];
            onChangeAndFocus({ targets: opened, isOpen: true }, `[name="${amount}-${opened[0]?.key ?? ""}"]`);
          }}>Change</button>
          {targets.length > 0 && <button type="button" className="button secondary" aria-label={`Didn't do it: ${name}`} onClick={skip}>Didn't do it</button>}
          {swapButton}
        </div>
      </fieldset>
    );
  }

  return (
    <fieldset className="numbers">
      {legend}
      {nameField}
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
        {!isNew && <button type="button" className="button secondary" aria-label={`Didn't do it: ${name}`} onClick={skip}>Didn't do it</button>}
        {swapButton}
      </div>
    </fieldset>
  );
}
