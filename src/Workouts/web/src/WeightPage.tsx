import { describeDate, useToday } from "@lifesync/shared/dates";
import { DeletePage } from "@lifesync/shared/DeletePage";
import { Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useLoaderData, useParams, useRevalidator } from "react-router";
import { Check } from "./Check";
import { firstDate } from "./dates";
import { showWeight, unitOf } from "./numbers";
import { checkEntry, compareWeeks, deleteWeight, deleteWeights, describeWeight, saveWeight, type WeightState } from "./weight";

/** Every weight, and a form to add or correct one. The first one needs an agreement, because this is health data. */
export function WeightPage() {
  const state = useLoaderData<WeightState | null>();
  const isTracked = state?.isTracked ?? false;
  const weights = state?.weights ?? [];
  const today = useToday();
  const [isMetric, setIsMetric] = useState(state?.inKilograms ?? false);
  const [otherDate, setOtherDate] = useState<string | null>(null);
  const date = otherDate ?? today; // Moves on with the day, so that a page that was left open doesn't replace yesterday's weight.
  const [draft, setDraft] = useState({ weight: "", inKilograms: isMetric });
  const [agrees, setAgrees] = useState(false);
  const [message, setMessage] = useState("");
  const { revalidate } = useRevalidator();
  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "weight",
    check: () => {
      setMessage("");
      return checkEntry({ date, weight: showWeight(draft, isMetric), inKilograms: isMetric }, today, isTracked || agrees, !isTracked);
    },
    send: saveWeight,
    onSaved: async (_, saved) => {
      await revalidate();
      changeAndFocus(() => {
        setDraft({ ...draft, weight: "" });
        setMessage(`Saved for ${describeDate(saved.date)}: ${describeWeight(saved, isMetric)}.`);
      }, ".saved");
    },
  });
  const comparison = compareWeeks(weights, today, isMetric);

  return (
    <FormPage heading={isTracked ? "Your weight" : "Track your weight"} {...page}>
      {message && <p className="saved" tabIndex={-1}>{message}</p>}
      <p>{comparison ?? "You get the average of each week, because single days go up and down."}</p>
      <div className="unit">
        <span aria-live="polite">Weights are in {isMetric ? "kilograms" : "pounds"}.</span>
        <button type="button" className="button secondary" onClick={() => { setIsMetric(!isMetric); }}>Use {isMetric ? "pounds" : "kilograms"}</button>
      </div>
      <Field name="date" label="Date" error={errors["date"]}>
        {(attributes) => <input {...attributes} type="date" required min={firstDate} max={today} value={date} onChange={(event) => { setOtherDate(event.target.value === today ? null : event.target.value); }} />}
      </Field>
      <Field name="weight" label={`Weight (${unitOf(isMetric)})`} error={errors["weight"]}>
        {(attributes) => <input {...attributes} className="short" inputMode="decimal" required value={showWeight(draft, isMetric)} onChange={(event) => { setDraft({ weight: event.target.value, inKilograms: isMetric }); }} />}
      </Field>
      {!isTracked && (
        <>
          <h2>Before anything is stored</h2>
          <ul>
            <li>LifeSync stores each weight that you enter, with its date. It uses them to compare your weight from week to week.</li>
            <li>No other user can see them, and they aren't shared with anyone.</li>
            <li>If you have a health condition, or have had an eating disorder, ask a doctor before you track your weight.</li>
            <li>You can delete one weight, or all of them, at any time.</li>
          </ul>
          <Check name="agrees" error={errors["agrees"]} isChecked={agrees} onChange={setAgrees}>
            I'm 18 or older, and I agree that LifeSync stores this about me
          </Check>
        </>
      )}
      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save weight"}</button>
        {isTracked ? <Link to="/weight/delete">Stop and delete all weights</Link> : <Link to="/">Cancel</Link>}
      </div>
      {weights.length > 0 && (
        <>
          <h2>All weights</h2>
          <p>To correct one, save it again for the same date.</p>
          <ul className="weights">
            {weights.map((weight) => {
              const day = describeDate(weight.date, "medium");
              return (
                <li key={weight.date}>
                  <span>{day}: {describeWeight(weight, isMetric)}</span>
                  <Link to={`/weight/${weight.date}/delete`} aria-label={`Delete ${day}`}>Delete</Link>
                </li>
              );
            })}
          </ul>
        </>
      )}
    </FormPage>
  );
}

export function DeleteWeightPage() {
  const state = useLoaderData<WeightState | null>();
  const { date } = useParams();
  const weight = state?.weights.find((each) => each.date === date);
  return weight ? (
    <DeletePage thing="weight" title={`the weight of ${describeDate(weight.date, "medium")}`} send={() => deleteWeight(weight.date)} next="/weight" back="/weight">
      <p>It was {describeWeight(weight, weight.inKilograms)}. Your other weights stay.</p>
    </DeletePage>
  ) : <NotFoundPage />;
}

export function DeleteWeightsPage() {
  const state = useLoaderData<WeightState | null>();
  return state?.isTracked ? (
    <DeletePage thing="weights" title="all your weights" send={deleteWeights} next="/" back="/weight">
      <p>The start page won't ask for your weight anymore. If you have a goal, it stays, with the weight that you entered for it.</p>
    </DeletePage>
  ) : <NotFoundPage />;
}
