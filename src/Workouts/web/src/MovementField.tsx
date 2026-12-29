import { Field } from "@lifesync/shared/Field";
import type { Row } from "@lifesync/shared/rows";
import { SuggestingInput } from "@lifesync/shared/SuggestingInput";
import type { Errors } from "@lifesync/shared/useForm";
import { longestMovement, useMovements } from "./days";
import { suggestMovements } from "./movements";

interface MovementFieldProps {
  movement: Row<{ name: string }>;
  label: string;
  hint?: string | undefined;
  required?: boolean;
  errors: Errors;
  onChange: (name: string) => void;
  /** What Enter does with a name that was typed. Leave out to send the form. */
  onEnter?: () => void;
}

/** The name of a movement: a suggestion, or the person's own. */
export function MovementField({ movement: { key, name }, label, hint, required = true, errors, onChange, onEnter }: MovementFieldProps) {
  const known = useMovements();
  return (
    <Field name={`movement-${key}`} label={label} hint={hint} error={errors[`movement-${key}`]}>
      {(attributes) => (
        <SuggestingInput attributes={attributes} required={required} maxLength={longestMovement} value={name} suggest={(typed) => suggestMovements(typed, known)} onType={onChange} onPick={onChange} {...(onEnter && { onEnter })} />
      )}
    </Field>
  );
}
