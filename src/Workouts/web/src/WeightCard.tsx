import { useToday } from "@lifesync/shared/dates";
import { Field } from "@lifesync/shared/Field";
import { useForm } from "@lifesync/shared/useForm";
import { useLayoutEffect, useRef, useState } from "react";
import { Link, useRevalidator } from "react-router";
import { unitOf } from "./numbers";
import { checkEntry, compareWeeks, describeWeight, saveWeight, type WeightState } from "./weight";

interface WeightCardProps {
  state: WeightState;
  /** Hears whether the form has errors, for the title of the page. Has to stay the same function. */
  onErrors: (hasErrors: boolean) => void;
}

/** On the start page: asks for today's weight until there is one, and compares this week with last week. */
export function WeightCard({ state: { inKilograms, weights }, onErrors }: WeightCardProps) {
  const today = useToday();
  const saved = weights.find(({ date }) => date === today);
  const isDone = saved !== undefined;
  const summaryLine = useRef<HTMLParagraphElement>(null);
  const hasSaved = useRef(false);
  const { revalidate } = useRevalidator();

  // Moves focus when the field is replaced by what was saved, which is a moment after the new data has arrived.
  useLayoutEffect(() => {
    if (isDone && hasSaved.current) {
      hasSaved.current = false;
      summaryLine.current?.focus();
    }
  }, [isDone]);

  const summary = [saved && `Today: ${describeWeight(saved, inKilograms)}.`, compareWeeks(weights, today, inKilograms)].filter(Boolean).join(" ");
  return (
    <section className="ask weight" aria-labelledby="your-weight">
      <h2 id="your-weight">Your weight</h2>
      {summary && <p ref={summaryLine} tabIndex={-1}>{summary}</p>}
      {!isDone && <TodayForm key={today} date={today} inKilograms={inKilograms} onErrors={onErrors} onSaved={() => { hasSaved.current = true; return revalidate(); }} />}
      <Link to="/weight">All weights</Link>
    </section>
  );
}

interface TodayFormProps extends Pick<WeightCardProps, "onErrors"> {
  date: string;
  inKilograms: boolean;
  onSaved: () => Promise<void>;
}

function TodayForm({ date, inKilograms, onErrors, onSaved }: TodayFormProps) {
  const [typed, setTyped] = useState("");
  const { page: { form, failure, hasErrors, onSubmit }, errors, saving } = useForm({
    thing: "weight",
    check: () => checkEntry({ date, weight: typed, inKilograms }, date),
    send: saveWeight,
    onSaved,
  });
  useLayoutEffect(() => {
    onErrors(hasErrors);
    return () => { onErrors(false); };
  }, [onErrors, hasErrors]);
  return (
    <form ref={form} noValidate onSubmit={onSubmit}>
      {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      <Field name="weight" label={`Weight today (${unitOf(inKilograms)})`} error={errors["weight"]}>
        {(attributes) => <input {...attributes} className="short" inputMode="decimal" required value={typed} onChange={(event) => { setTyped(event.target.value); }} />}
      </Field>
      <button className="button secondary" disabled={saving}>{saving ? "Saving…" : "Save weight"}</button>
    </form>
  );
}
