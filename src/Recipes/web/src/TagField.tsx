import { useRef, useState, type KeyboardEvent } from "react";
import { Field } from "./Field";
import { addTag, suggestTags, tagLength } from "./tags";

interface TagFieldProps {
  name: string;
  label: string;
  hint?: string;
  error?: string | undefined;
  tags: string[];
  /** What is typed but not added yet. */
  typed: string;
  /** The tags to suggest. */
  known: string[];
  onChange: (tags: string[], typed: string) => void;
}

/** Chooses any number of tags, with suggestions while typing. Follows the "combobox" pattern that screen readers know. */
export function TagField({ name, label, hint, error, tags, typed, known, onChange }: TagFieldProps) {
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(-1); // The suggestion that Enter would add, or -1 for what was typed.
  const [news, setNews] = useState("");
  const input = useRef<HTMLInputElement>(null);
  const suggestions = open ? suggestTags(known, tags, typed) : [];
  const listId = `${name}-suggestions`;
  const optionId = (index: number) => `${listId}-${String(index)}`;

  const show = (shown: boolean, index = -1) => {
    setOpen(shown);
    setActive(index);
  };

  const add = (newTags: string[], rest = "") => {
    const added = newTags.reduce((all, tag) => addTag(all, tag, known), tags);
    setNews(added === tags ? "" : `Added ${added.at(-1) ?? ""}.`);
    show(false);
    onChange(added, rest);
  };

  /** A comma adds the tag before it. Phone keyboards often don't say which key was pressed, so this looks at the text. */
  const type = (text: string) => {
    const parts = text.split(",");
    const rest = parts.pop() ?? "";
    if (parts.length > 0) {
      add(parts, rest);
    } else {
      show(true);
      onChange(tags, text);
    }
  };

  const remove = (tag: string) => {
    setNews(`Removed ${tag}.`);
    onChange(tags.filter((other) => other !== tag), typed);
    input.current?.focus(); // The button that had focus is gone.
  };

  const move = (step: 1 | -1) => {
    const all = suggestTags(known, tags, typed);
    const from = active === -1 && step === -1 ? 0 : active;
    const next = all.length === 0 ? -1 : (from + step + all.length) % all.length;
    show(true, next);
  };

  const press = (event: KeyboardEvent) => {
    if (event.nativeEvent.isComposing) {
      return; // Still choosing a character, for example in Japanese.
    }

    if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      move(event.key === "ArrowDown" ? 1 : -1);
    } else if (event.key === "Escape" && open) {
      show(false);
    } else if (event.key === "Enter" && (suggestions[active] ?? typed.trim())) {
      add([suggestions[active] ?? typed]);
    } else {
      return; // Including Enter in an empty field, which sends the form.
    }

    event.preventDefault();
  };

  return (
    <div className="tags">
      <Field name={name} label={label} hint={hint} error={error}>
        {(attributes) => (
          <input
            {...attributes}
            ref={input}
            role="combobox"
            autoComplete="off"
            aria-autocomplete="list"
            aria-expanded={suggestions.length > 0}
            aria-controls={suggestions.length > 0 ? listId : undefined}
            aria-activedescendant={suggestions[active] === undefined ? undefined : optionId(active)}
            maxLength={tagLength}
            value={typed}
            onChange={(event) => { type(event.target.value); }}
            onClick={() => { show(true); }}
            onBlur={() => { show(false); }}
            onKeyDown={press}
          />
        )}
      </Field>
      {suggestions.length > 0 && (
        <ul id={listId} role="listbox" aria-label="Suggestions" onMouseDown={(event) => { event.preventDefault(); /* Keeps focus in the field. */ }}>
          {suggestions.map((tag, index) => (
            <li
              key={tag}
              id={optionId(index)}
              ref={index === active ? (option) => { option?.scrollIntoView({ block: "nearest" }); } : undefined}
              role="option"
              aria-selected={index === active}
              onClick={() => { add([tag]); }}
            >{tag}</li>
          ))}
        </ul>
      )}
      {tags.length > 0 && (
        <div className="chosen">
          {tags.map((tag) => (
            <button key={tag} type="button" aria-label={`Remove ${tag}`} onClick={() => { remove(tag); }}>
              {tag} <span aria-hidden="true">×</span>
            </button>
          ))}
        </div>
      )}
      <span className="unseen" aria-live="polite">{news}</span>
    </div>
  );
}
