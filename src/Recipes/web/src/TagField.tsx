import { Field } from "@lifesync/shared/Field";
import { SuggestingInput } from "@lifesync/shared/SuggestingInput";
import { useRef, useState } from "react";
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

/** Chooses any number of tags, with suggestions while typing. */
export function TagField({ name, label, hint, error, tags, typed, known, onChange }: TagFieldProps) {
  const [news, setNews] = useState("");
  const input = useRef<HTMLInputElement>(null);

  const add = (newTags: string[], rest = "") => {
    const added = newTags.reduce((all, tag) => addTag(all, tag, known), tags);
    setNews(added === tags ? "" : `Added ${added.at(-1) ?? ""}.`);
    onChange(added, rest);
  };

  /** A comma adds the tag before it. Phone keyboards often don't say which key was pressed, so this looks at the text. */
  const type = (text: string) => {
    const parts = text.split(",");
    const rest = parts.pop() ?? "";
    if (parts.length > 0) {
      add(parts, rest);
    } else {
      onChange(tags, text);
    }
  };

  const remove = (tag: string) => {
    setNews(`Removed ${tag}.`);
    onChange(tags.filter((other) => other !== tag), typed);
    input.current?.focus(); // The button that had focus is gone.
  };

  return (
    <div className="tags">
      <Field name={name} label={label} hint={hint} error={error}>
        {(attributes) => (
          <SuggestingInput
            attributes={attributes}
            ref={input}
            maxLength={tagLength}
            value={typed}
            suggest={(text) => suggestTags(known, tags, text)}
            browsable
            onType={type}
            onPick={(tag) => { add([tag]); }}
            onEnter={() => { add([typed]); }}
          />
        )}
      </Field>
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
