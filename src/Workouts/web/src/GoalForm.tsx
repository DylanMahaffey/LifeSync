import { Choice, Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { useForm } from "@lifesync/shared/useForm";
import { useState, type ReactNode } from "react";
import { Link, useLoaderData, useNavigate, useSearchParams } from "react-router";
import { activities, checkGoal, draftGoal, formulas, goals, paces, saveGoal, showHeight, typeHeight, type GoalDraft, type GoalState } from "./goal";
import { showWeight } from "./numbers";

/** Asks for a goal, and for what it takes to calculate its numbers. A new one also needs an agreement, because this is health data. */
export function GoalForm() {
  const state = useLoaderData<GoalState | null>();
  const [search] = useSearchParams();
  const [saved] = useState(state?.goal ?? null); // Stays the same after saving, while the next page opens.
  const [isMetric, setIsMetric] = useState(saved?.inKilograms ?? state?.usesKilograms ?? false);
  const [draft, setDraft] = useState(() => draftGoal(saved, search.get("goal"), isMetric));
  const navigate = useNavigate();
  const { page, errors, saving } = useForm({
    thing: "goal",
    check: () => checkGoal(draft, isMetric, saved),
    send: saveGoal,
    onSaved: () => navigate("/goal", { replace: true }), // So that Back doesn't lead to the form.
  });
  const change = (changes: Partial<GoalDraft>) => { setDraft({ ...draft, ...changes }); };
  const height = showHeight(draft.height, isMetric);

  const heightField = (name: "centimeters" | "feet" | "inches", label: string) => (
    <Field name={name} label={label} error={errors[name]}>
      {(attributes) => <input {...attributes} inputMode="numeric" required={name !== "inches"} value={height[name]} onChange={(event) => { change({ height: typeHeight(height, name, event.target.value) }); }} />}
    </Field>
  );

  return (
    <FormPage heading={saved ? "Change your goal" : "Set a goal"} {...page}>
      <p>{saved ? "Saving calculates your numbers again." : "This gives you a number of calories and a range of protein for each day."}</p>
      <h2>Your goal</h2>
      <Choice name="kind" label="Goal" error={errors["kind"]} required value={draft.kind} choices={{ "": "Choose a goal", ...goals }} onChange={(kind) => { change({ kind }); }} />
      {draft.kind === "LoseWeight" && <Choice name="pace" label="Pace" error={undefined} value={draft.pace} choices={paces} onChange={(pace) => { change({ pace }); }} />}
      <h2>About you</h2>
      <div className="unit">
        <span aria-live="polite">Your height and weight are in {isMetric ? "centimeters and kilograms" : "feet, inches and pounds"}.</span>
        <button type="button" className="button secondary" onClick={() => { setIsMetric(!isMetric); }}>Use {isMetric ? "feet and pounds" : "centimeters and kilograms"}</button>
      </div>
      <div className="row">
        {isMetric ? heightField("centimeters", "Height (cm)") : <>{heightField("feet", "Height (feet)")}{heightField("inches", "Height (inches)")}</>}
        <Field name="weight" label={`Weight (${isMetric ? "kg" : "lb"})`} error={errors["weight"]}>
          {(attributes) => <input {...attributes} inputMode="decimal" required value={showWeight(draft, isMetric)} onChange={(event) => { change({ weight: event.target.value, inKilograms: isMetric }); }} />}
        </Field>
      </div>
      <Field name="birthYear" label="Year of birth" error={errors["birthYear"]}>
        {(attributes) => <input {...attributes} className="short" inputMode="numeric" autoComplete="bday-year" required value={draft.birthYear} onChange={(event) => { change({ birthYear: event.target.value }); }} />}
      </Field>
      <Choice name="activity" label="Activity" error={errors["activity"]} required value={draft.activity} choices={{ "": "Choose what fits you best", ...activities }} onChange={(activity) => { change({ activity }); }} />
      <Choice name="formula" label="Formula for calories" hint="There is one for women and one for men. Choose what fits your body best." error={errors["formula"]} required value={draft.formula} choices={{ "": "Choose a formula", ...formulas }} onChange={(formula) => { change({ formula }); }} />
      <Check name="canUseNumbers" error={errors["canUseNumbers"]} isChecked={draft.canUseNumbers} onChange={(canUseNumbers) => { change({ canUseNumbers }); }}>
        I'm 18 or older, and not pregnant or breastfeeding
      </Check>
      {!saved && (
        <>
          <h2>Before anything is stored</h2>
          <ul>
            <li>LifeSync stores your goal, the answers above, and any numbers that you choose yourself later. It uses them for your calories and protein.</li>
            <li>No other user can see them, and they aren't shared with anyone.</li>
            <li>The numbers are estimates and not medical advice. If you have a health condition, or have had an eating disorder, ask a doctor before you use them.</li>
            <li>You can delete your goal and all of these answers at any time.</li>
          </ul>
          <Check name="agrees" error={errors["agrees"]} isChecked={draft.agrees} onChange={(agrees) => { change({ agrees }); }}>
            I agree that LifeSync stores this about me
          </Check>
        </>
      )}
      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save goal"}</button>
        <Link to={saved ? "/goal" : "/"} replace>Cancel</Link>
      </div>
    </FormPage>
  );
}

interface CheckProps {
  name: string;
  error: string | undefined;
  isChecked: boolean;
  onChange: (isChecked: boolean) => void;
  children: ReactNode;
}

/** A box that has to be checked. */
function Check({ name, error, isChecked, onChange, children }: CheckProps) {
  return (
    <div className="check">
      <label>
        <input
          type="checkbox"
          name={name}
          required
          checked={isChecked}
          onChange={(event) => { onChange(event.target.checked); }}
          {...(error && { "aria-invalid": true, "aria-describedby": `${name}-error` })}
        />
        <span>{children}</span>
      </label>
      {error && <span id={`${name}-error`} className="field-validation-error" data-valmsg-for={name}>{error}</span>}
    </div>
  );
}
