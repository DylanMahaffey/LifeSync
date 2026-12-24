import type { ReactNode } from "react";

interface FieldProps {
  name: string;
  label: string;
  error: string | undefined;
  /** Draws the control. The attributes tie it to its label and its error. */
  children: (attributes: object) => ReactNode;
}

export function Field({ name, label, error, children }: FieldProps) {
  const errorId = `${name}-error`;
  return (
    <div className="field">
      <label htmlFor={name}>{label}</label>
      {children({ id: name, name, ...(error && { "aria-invalid": true, "aria-describedby": errorId }) })}
      {error && <span id={errorId} className="field-validation-error" data-valmsg-for={name}>{error}</span>}
    </div>
  );
}

interface ChoiceProps<T extends string> extends Omit<FieldProps, "children"> {
  value: T;
  /** What each choice says. The one for "" means that nothing is chosen. */
  choices: Partial<Record<T, string>>;
  required?: boolean;
  onChange: (value: T) => void;
}

/** A list to choose one thing from. */
export function Choice<T extends string>({ value, choices, required = false, onChange, ...field }: ChoiceProps<T>) {
  return (
    <Field {...field}>
      {(attributes) => (
        <select {...attributes} value={value} required={required} onChange={(event) => { onChange(event.target.value as T); }}>
          {Object.entries(choices as Record<string, string>).map(([choice, label]) => <option key={choice} value={choice}>{label}</option>)}
        </select>
      )}
    </Field>
  );
}
