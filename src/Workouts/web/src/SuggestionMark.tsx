import type { Suggestion } from "./suggestions";

interface SuggestionMarkProps {
  suggestion: Suggestion;
  /** Whether the movement is counted in time, and not in reps. */
  isTimed: boolean;
  /** So that something else can refer to it. */
  id?: string;
  /** The movement, when that isn't clear from the place. */
  name?: string;
}

/** A green plus or a red minus, with words, because not everyone sees the colors. How much to change is up to the person. */
export function SuggestionMark({ suggestion, isTimed, id, name }: SuggestionMarkProps) {
  const isUp = suggestion === "Up";
  const words = isUp ? `Ready for more weight or ${isTimed ? "time" : "reps"}` : "Make it easier, or rest more between sets or days";
  return (
    <p id={id} className={`suggestion ${isUp ? "up" : "down"}`}>
      <span className="sign" aria-hidden="true">{isUp ? "+" : "−"}</span>
      <span>{name && <strong>{name}: </strong>}{words}</span>
    </p>
  );
}
