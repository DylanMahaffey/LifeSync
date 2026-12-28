import { useState, type KeyboardEvent, type Ref } from "react";

interface SuggestingInputProps {
  /** From the field that this is in. */
  attributes: { id: string };
  ref?: Ref<HTMLInputElement>;
  required?: boolean;
  maxLength: number;
  value: string;
  /** What to suggest for a text. */
  suggest: (typed: string) => string[];
  /** Whether a click or an arrow key also shows suggestions before anything is typed. */
  browsable?: boolean;
  onType: (text: string) => void;
  onPick: (suggestion: string) => void;
  /** What Enter does with a text that isn't a suggestion. Leave out to send the form, as usual. */
  onEnter?: () => void;
}

/** A text field with suggestions, which people can ignore. Follows the "combobox" pattern that screen readers know. */
export function SuggestingInput({ attributes, ref, required = false, maxLength, value, suggest, browsable = false, onType, onPick, onEnter }: SuggestingInputProps) {
  const [shown, setShown] = useState<"none" | "matches" | "all">("none");
  const [active, setActive] = useState(-1); // The suggestion that Enter would pick, or -1 for what was typed.
  const isTyped = value.trim() !== "";
  const suggestions = shown === "all" || (shown === "matches" && isTyped) ? suggest(value) : [];
  const listId = `${attributes.id}-suggestions`;
  const optionId = (index: number) => `${listId}-${String(index)}`;

  const show = (next: typeof shown, index = -1) => {
    setShown(next);
    setActive(index);
  };

  const pick = (suggestion: string) => {
    show("none");
    onPick(suggestion);
  };

  const move = (step: 1 | -1) => {
    const { length } = suggest(value);
    const from = active === -1 && step === -1 ? 0 : active;
    show(browsable ? "all" : "matches", length === 0 ? -1 : (from + step + length) % length);
  };

  const press = (event: KeyboardEvent) => {
    if (event.nativeEvent.isComposing) {
      return; // Still choosing a character, for example in Japanese.
    }

    const chosen = suggestions[active];
    if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      move(event.key === "ArrowDown" ? 1 : -1);
    } else if (event.key === "Escape" && suggestions.length > 0) {
      show("none");
    } else if (event.key === "Enter" && chosen !== undefined) {
      pick(chosen);
    } else if (event.key === "Enter" && onEnter && isTyped) {
      show("none");
      onEnter();
    } else {
      return; // Including any other Enter, which sends the form.
    }

    event.preventDefault();
  };

  return (
    <div className="suggesting">
      <input
        {...attributes}
        ref={ref}
        role="combobox"
        autoComplete="off"
        aria-autocomplete="list"
        aria-expanded={suggestions.length > 0}
        aria-controls={suggestions.length > 0 ? listId : undefined}
        aria-activedescendant={suggestions[active] === undefined ? undefined : optionId(active)}
        required={required}
        maxLength={maxLength}
        value={value}
        onChange={(event) => { show("matches"); onType(event.target.value); }}
        onClick={() => { if (browsable) { show("all"); } }}
        onBlur={() => { show("none"); }}
        onKeyDown={press}
      />
      {suggestions.length > 0 && (
        <ul id={listId} role="listbox" aria-label="Suggestions" onMouseDown={(event) => { event.preventDefault(); /* Keeps focus in the field. */ }}>
          {suggestions.map((suggestion, index) => (
            <li
              key={suggestion}
              id={optionId(index)}
              ref={index === active ? (option) => { option?.scrollIntoView({ block: "nearest" }); } : undefined}
              role="option"
              aria-selected={index === active}
              onClick={() => { pick(suggestion); }}
            >{suggestion}</li>
          ))}
        </ul>
      )}
    </div>
  );
}
