import { useLayoutEffect } from "react";
import { Link, useRevalidator } from "react-router";
import { useSkip } from "./missed";

interface MissedCardProps {
  missed: string[];
  /** Hears whether skipping failed, for the title of the page. Has to stay the same function. */
  onErrors: (hasErrors: boolean) => void;
}

/** On the start page: asks about planned days without a log, until each one is filled in or skipped. */
export function MissedCard({ missed, onErrors }: MissedCardProps) {
  const { revalidate } = useRevalidator();
  const { failure, skipping, skip } = useSkip(".missed", async () => {
    await revalidate();
    document.querySelector("h1")?.focus(); // The card is gone, or about to be.
  });
  const hasFailed = failure !== "";
  useLayoutEffect(() => {
    onErrors(hasFailed);
    return () => { onErrors(false); };
  }, [onErrors, hasFailed]);

  const isOne = missed.length === 1;
  return (
    <section className="ask missed" aria-labelledby="missed-sessions">
      <h2 id="missed-sessions">{isOne ? "1 session without a log" : `${String(missed.length)} sessions without a log`}</h2>
      {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      <p>Your program has {isOne ? "a workout on a day" : "workouts on days"} of the last two weeks where nothing is logged.</p>
      <div className="actions">
        <Link className="button" to="/missed">Fill {isOne ? "it" : "them"} in</Link>
        <button type="button" className="button secondary" disabled={skipping} onClick={() => { skip(missed.at(-1) ?? ""); }}>{skipping ? "Skipping…" : isOne ? "Skip it" : "Skip all"}</button>
      </div>
    </section>
  );
}
