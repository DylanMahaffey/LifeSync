import type { ReactNode } from "react";

interface CheckProps {
  name: string;
  error: string | undefined;
  isChecked: boolean;
  onChange: (isChecked: boolean) => void;
  children: ReactNode;
}

/** A box that has to be checked. */
export function Check({ name, error, isChecked, onChange, children }: CheckProps) {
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
