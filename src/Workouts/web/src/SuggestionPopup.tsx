import { useEffect, useRef } from "react";
import { useNavigate } from "react-router";
import { weekAddress } from "./program";
import { setSuggestionsSeen, type Suggestions } from "./suggestions";

interface SuggestionPopupProps {
  programName: string;
  suggestions: Suggestions;
}

/** Says once, after a round of the program, that there is something to change. It leads to the first week that has it. */
export function SuggestionPopup({ programName, suggestions: { days, roundEnd } }: SuggestionPopupProps) {
  const popup = useRef<HTMLDialogElement>(null);
  const isLeft = useRef(false);
  const navigate = useNavigate();
  const all = days.flatMap(({ movements }) => movements);
  const hasMore = all.includes("Up");
  const hasLess = all.includes("Down");

  useEffect(() => {
    popup.current?.showModal();
  }, []);

  // Escape closes it too. Browsers can say so a second later, or only once it is closed, so this listens to both. The page
  // then goes on from its heading, because the popup is gone.
  const leave = () => {
    if (!isLeft.current) {
      isLeft.current = true;
      popup.current?.close();
      void setSuggestionsSeen(roundEnd);
      document.querySelector("h1")?.focus();
    }
  };

  return (
    <dialog ref={popup} aria-labelledby="popup-title" aria-describedby="popup-text" onCancel={leave} onClose={leave}>
      <h2 id="popup-title">Congrats on a great program!</h2>
      <p id="popup-text">
        You finished {programName}. {hasMore && "It looks like it's time for a challenge. "}
        {hasLess && `We ${hasMore ? "also " : ""}have some suggestions to make your next workouts even better.`}
      </p>
      <div className="actions">
        <button className="button" onClick={() => {
          leave();
          void navigate(weekAddress(days[0]?.weekId ?? ""));
        }}>See suggestions</button>
        <button className="button secondary" onClick={leave}>Not now</button>
      </div>
    </dialog>
  );
}
