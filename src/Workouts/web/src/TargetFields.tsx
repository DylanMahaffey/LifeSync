import { Field } from "@lifesync/shared/Field";
import type { Row } from "@lifesync/shared/rows";
import type { Errors } from "@lifesync/shared/useForm";
import { showWeight, unitOf, type TargetDraft } from "./numbers";

interface TargetFieldsProps {
  target: Row<TargetDraft>;
  isTimed: boolean;
  /** Whether a range of reps can be filled in, and not only one number. */
  hasRange?: boolean;
  /** Which set this is, such as "Set 2". Left out when that is clear. */
  set?: string | undefined;
  usesKilograms: boolean;
  errors: Errors;
  onChange: (changes: Partial<Row<TargetDraft>>) => void;
}

/** The reps or the time, and the weight. */
export function TargetFields({ target, isTimed, hasRange = false, set, usesKilograms, errors, onChange }: TargetFieldsProps) {
  const amounts = isTimed ? [{ part: "time", label: "time (seconds or 1:30)" }] as const
    : hasRange ? [{ part: "reps", label: "reps from" }, { part: "repsTo", label: "reps to" }] as const
      : [{ part: "reps", label: "reps" }] as const;
  const describe = (what: string) => (set ? `${set}: ${what}` : what.replace(/^./, (first) => first.toUpperCase()));
  return (
    <>
      {amounts.map(({ part, label }) => (
        <Field key={part} name={`${part}-${target.key}`} label={describe(label)} error={errors[`${part}-${target.key}`]}>
          {(attributes) => <input {...attributes} inputMode={isTimed ? "text" : "numeric"} value={target[part]} onChange={(event) => { onChange({ [part]: event.target.value }); }} />}
        </Field>
      ))}
      <Field name={`weight-${target.key}`} label={describe(`weight (${unitOf(usesKilograms)})`)} error={errors[`weight-${target.key}`]}>
        {(attributes) => <input {...attributes} inputMode="decimal" value={showWeight(target, usesKilograms)} onChange={(event) => { onChange({ weight: event.target.value, inKilograms: usesKilograms }); }} />}
      </Field>
    </>
  );
}

interface TimeButtonProps {
  name: string;
  isTimed: boolean;
  onChange: (isTimed: boolean) => void;
}

/** Switches a movement between reps and time. */
export function TimeButton({ name, isTimed, onChange }: TimeButtonProps) {
  const label = isTimed ? "Reps instead of time" : "Time instead of reps";
  return <button type="button" className="button secondary" aria-label={`${label} for ${name}`} onClick={() => { onChange(!isTimed); }}>{label}</button>;
}
