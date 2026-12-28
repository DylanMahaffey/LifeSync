import { Choice, Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { changeRow, withoutRow } from "@lifesync/shared/rows";
import { SuggestingInput } from "@lifesync/shared/SuggestingInput";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useNavigate } from "react-router";
import { checkDraft, moveRow, movementsOf, newMovement, type Draft } from "./dayDraft";
import { longestMovement, longestTitle, mostMovements, saveDay, useMovements, type Day } from "./days";
import { suggestMovements } from "./movements";

interface DayFormProps {
  heading: string;
  /** The day to edit. Leave out to add a new one. */
  saved?: Day;
  /** The days that a new one can copy its movements from. */
  others?: Day[];
}

export function DayForm({ heading, saved, others = [] }: DayFormProps) {
  const [opened] = useState(saved); // Stays the version that is being edited, even if a newer one is loaded.
  const [draft, setDraft] = useState<Draft>(() => ({ title: saved?.title ?? "", movements: saved ? movementsOf(saved) : [newMovement()] }));
  const [copied, setCopied] = useState(""); // The ID of the day that was copied.
  const [beforeCopy, setBeforeCopy] = useState(draft.movements);
  const [news, setNews] = useState(""); // Tells people who can't see it what happened to the movements.
  const known = useMovements();
  const navigate = useNavigate();
  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "day template",
    check: () => checkDraft(draft),
    send: (day) => saveDay(day, opened),
    onSaved: () => navigate("/", { replace: true }), // So that Back doesn't lead to the form.
  });
  const { title, movements } = draft;

  const changeMovements = (changed: Draft["movements"]) => { setDraft({ ...draft, movements: changed }); };

  /** Fills in the movements of another day. Choosing no day brings back what was there before. */
  const copyFrom = (id: string) => {
    const day = others.find((other) => other.id === id);
    if (copied === "") {
      setBeforeCopy(movements);
    }

    setCopied(id);
    changeMovements(day ? movementsOf(day) : beforeCopy);
    setNews(day ? `The movements of ${day.title} are filled in.` : "The movements are back to what they were before.");
  };

  /** Adds an empty row at this place, for the person to go on in. */
  const addMovement = (index: number) => {
    if (movements.length < mostMovements) {
      const added = newMovement();
      changeAndFocus(() => { changeMovements(movements.toSpliced(index, 0, added)); }, `[name="movement-${added.key}"]`);
    }
  };

  /** Keeps focus on the same button, so that it can be pressed again. At either end only the other button is left. */
  const move = (key: string, step: 1 | -1) => {
    const moved = moveRow(movements, key, step);
    const index = moved.findIndex((row) => row.key === key);
    const isAtEnd = index === (step === 1 ? moved.length - 1 : 0);
    const next = (step === 1) === isAtEnd ? "up" : "down";
    changeAndFocus(() => {
      changeMovements(moved);
      setNews(`${moved[index]?.name.trim() || "The empty movement"} is now movement ${String(index + 1)}.`);
    }, `#${next}-${key}`);
  };

  return (
    <FormPage heading={heading} {...page}>
      {others.length > 0 && (
        <Choice name="copy" label="Copy from another day" hint="Fills in its movements, for you to change." error={undefined} value={copied} choices={{ "": "Don't copy", ...Object.fromEntries(others.map(({ id, title: name }) => [id, name])) }} onChange={copyFrom} />
      )}
      <Field name="title" label="Title" error={errors["title"]}>
        {(attributes) => (
          <input {...attributes} required maxLength={longestTitle} value={title} onChange={(event) => { setDraft({ ...draft, title: event.target.value }); }} />
        )}
      </Field>

      <h2>Movements</h2>
      <p>Pick a suggestion or type your own. Press Enter to add the next one.</p>
      {movements.map(({ key, name }, index) => {
        const number = String(index + 1);
        const rename = (typed: string) => { changeMovements(changeRow(movements, key, { name: typed })); };
        return (
          <div key={key} className="row movement">
            <Field name={`movement-${key}`} label={`Movement ${number}`} error={errors[`movement-${key}`]}>
              {(attributes) => (
                <SuggestingInput attributes={attributes} required={movements.length === 1} maxLength={longestMovement} value={name} suggest={(typed) => suggestMovements(typed, known)} onType={rename} onPick={rename} onEnter={() => { addMovement(index + 1); }} />
              )}
            </Field>
            <div className="moves">
              {index > 0 && <button type="button" id={`up-${key}`} className="button secondary" aria-label={`Move up movement ${number}`} onClick={() => { move(key, -1); }}>Move up</button>}
              {index < movements.length - 1 && <button type="button" id={`down-${key}`} className="button secondary" aria-label={`Move down movement ${number}`} onClick={() => { move(key, 1); }}>Move down</button>}
              {movements.length > 1 && (
                <button type="button" className="button secondary" aria-label={`Remove movement ${number}`} onClick={() => {
                  changeAndFocus(() => { changeMovements(withoutRow(movements, key)); }, "#add-movement");
                }}>Remove</button>
              )}
            </div>
          </div>
        );
      })}
      <span className="unseen" aria-live="polite">{news}</span>
      <button type="button" id="add-movement" className="button secondary" disabled={movements.length >= mostMovements} onClick={() => { addMovement(movements.length); }}>Add a movement</button>

      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save day template"}</button>
        <Link to="/" replace>Cancel</Link>
      </div>
    </FormPage>
  );
}
