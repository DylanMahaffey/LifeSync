import { Field } from "@lifesync/shared/Field";
import type { Errors } from "@lifesync/shared/useForm";
import { isGrams, macroKeys, macroNames, type Macros } from "./macros";

interface MacroFieldsProps {
  /** What the fields' names start with, when the page has more than one set. */
  start?: string;
  values: Record<keyof Macros, string>;
  errors: Errors;
  onChange: (changes: Partial<Record<keyof Macros, string>>) => void;
}

/** Asks for each of the macros. */
export function MacroFields({ start = "", values, errors, onChange }: MacroFieldsProps) {
  return macroKeys.map((macro) => (
    <Field key={macro} name={start + macro} label={isGrams(macro) ? `${macroNames[macro]} (g)` : macroNames[macro]} error={errors[start + macro]}>
      {(attributes) => (
        <input {...attributes} required inputMode="decimal" maxLength={10} value={values[macro]} onChange={(event) => { onChange({ [macro]: event.target.value }); }} />
      )}
    </Field>
  ));
}
