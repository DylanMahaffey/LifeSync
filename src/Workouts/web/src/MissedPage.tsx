import { describeDate, writeDate } from "@lifesync/shared/dates";
import { useNewId } from "@lifesync/shared/ids";
import { Page } from "@lifesync/shared/Page";
import { useLayoutEffect, useRef, useState } from "react";
import { Link, useLoaderData, useNavigate, useRevalidator } from "react-router";
import { findMissed, useSkip } from "./missed";
import type { Program } from "./program";
import { WorkoutForm } from "./WorkoutForm";
import { addWorkout, draftWorkouts, type loadStart } from "./workouts";

/** Goes through the missed sessions, one day at a time. Saving or skipping one shows the next. */
export function MissedPage() {
  const { program, workouts } = useLoaderData<typeof loadStart>();
  const [today] = useState(() => writeDate(new Date())); // Stays the same, or the oldest day would go at midnight, with what was typed for it.
  const missed = findMissed(program, workouts, today);
  const [date] = missed;
  const shown = useRef(date);

  // The address stays the same, so nothing else tells people that this is another day.
  useLayoutEffect(() => {
    if (shown.current !== date) {
      shown.current = date;
      document.querySelector("h1")?.focus();
    }
  }, [date]);

  return date === undefined ? (
    <Page heading="No missed sessions">
      <p>Every planned session of the last two weeks has a log, or you skipped it.</p>
      <div className="actions"><Link className="button" to="/">Back to today</Link></div>
    </Page>
  ) : <MissedDay key={date} date={date} missed={missed} program={program} />;
}

interface MissedDayProps {
  date: string;
  /** Every day that is left, with this one first. */
  missed: string[];
  program: Program;
}

function MissedDay({ date, missed, program }: MissedDayProps) {
  const getId = useNewId();
  const navigate = useNavigate();
  const { revalidate } = useRevalidator();
  const last = missed.at(-1) ?? date;
  const goOnAfter = (until: string) => until === last ? navigate("/", { replace: true }) : revalidate();
  const { failure, skipping, skip } = useSkip(".skip-session", goOnAfter);
  return (
    <WorkoutForm
      heading={`Missed session: ${describeDate(date)}`}
      startDate={date}
      {...draftWorkouts(program, date)}
      usesKilograms={program.usesKilograms}
      send={(workout) => addWorkout(getId(), workout)}
      oneDay={{
        hasFailed: failure !== "",
        isBusy: skipping,
        onSaved: () => goOnAfter(date),
        // Before the form, so that nobody has to go through it for a day that they didn't train.
        intro: (saving) => (
          <div className="skip-session">
            {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
            <p>{date === last ? "This is the last one." : `${String(missed.length - 1)} more after this one.`}</p>
            <div className="actions">
              <button type="button" className="button secondary" disabled={skipping || saving} onClick={() => { skip(date); }}>Skip</button>
              {date !== last && <button type="button" className="button secondary" disabled={skipping || saving} onClick={() => { skip(last); }}>Skip all</button>}
              <Link to="/">Finish later</Link>
            </div>
          </div>
        ),
      }}
    />
  );
}
