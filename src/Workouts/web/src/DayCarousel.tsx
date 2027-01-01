import { addDays, describeDate } from "@lifesync/shared/dates";
import { useLayoutEffect, useRef, useState, type ReactNode } from "react";
import { Link } from "react-router";
import { useBegin } from "./BeginPage";
import { MovementList } from "./DayTemplates";
import type { Program } from "./program";
import { changeAddress, daysAround, findSessions, isBefore, logAddress, useFirstCard, type DaySessions } from "./sessions";
import { planWorkout, type WorkoutContent, type WorkoutSummary } from "./workouts";

interface DayCarouselProps {
  program: Program;
  workouts: WorkoutSummary[];
  /** The day to start with, unless someone just changed another one. Needs a new key when it changes. */
  today: string;
}

/**
 * A card for each day of the current program, from a week ago to a week ahead. One is in the center, and the days beside it
 * show partly. People swipe, scroll or use the buttons. Only the card in the center can be used, so that nobody ends up on a
 * button that is half out of view.
 */
export function DayCarousel({ program, workouts, today }: DayCarouselProps) {
  const dates = Array.from({ length: 2 * daysAround + 1 }, (_, index) => addDays(today, index - daysAround))
    .filter((date) => !isBefore(program, date, today));
  const first = dates.indexOf(useFirstCard(today));
  const [center, setCenter] = useState(() => first >= 0 ? first : dates.indexOf(today));
  const [announced, setAnnounced] = useState("");
  const list = useRef<HTMLOListElement>(null);
  const goal = useRef<number | null>(null); // Where a button is scrolling to. The cards on the way there don't count.
  const start = useRef(center);
  const open = workouts.find(({ isFinished }) => !isFinished);
  const days = dates.map((date) => findSessions(program, workouts, date, today));

  // Before anything is painted, and without the smooth scrolling that the buttons have.
  useLayoutEffect(() => {
    if (list.current) {
      list.current.style.scrollBehavior = "auto";
      list.current.scrollLeft = start.current * widthOf(list.current);
      list.current.style.scrollBehavior = "";
    }
  }, []);

  const turnTo = (index: number) => {
    const day = days[index];
    if (!day || index === center) {
      return;
    }

    // The card in the center can't be used a moment from now, so focus can't stay in it.
    if (list.current?.children[center]?.contains(document.activeElement)) {
      list.current.focus({ preventScroll: true });
    }

    setCenter(index);
    setAnnounced(`${nameOf(day, today)}, ${describeDate(day.date, "medium")}: ${summarize(day)}`);
  };

  const scrollTo = (index: number) => {
    if (list.current) {
      goal.current = index;
      list.current.scrollLeft = index * widthOf(list.current);
      turnTo(index);
    }
  };

  const onScroll = () => {
    const width = list.current ? widthOf(list.current) : 0;
    if (!list.current || width === 0) {
      return;
    }

    const nearest = Math.min(Math.max(Math.round(list.current.scrollLeft / width), 0), days.length - 1);
    if (goal.current === null) {
      turnTo(nearest);
    } else if (goal.current === nearest) {
      goal.current = null;
    }
  };
  const onTakeOver = () => { goal.current = null; };

  return (
    <section className="carousel" aria-label="Your days">
      <ol ref={list} tabIndex={0} aria-label="Days" onScroll={onScroll} onPointerDown={onTakeOver} onWheel={onTakeOver} onKeyDown={onTakeOver}>
        {days.map((day, index) => (
          <li key={day.date} aria-current={day.date === today ? "date" : undefined} inert={index !== center}>
            <h2>{nameOf(day, today)}</h2>
            <p>{describeDate(day.date, "medium")}</p>
            <p className="summary">{summarize(day)}</p>
            {day.isChanged && day.done.length === 0 && <p>Changed for this day</p>}
            {day.done.length === 0 && day.movements.length > 0 && <MovementList names={day.movements} />}
            <DayActions day={day} today={today} open={open} plan={planWorkout(program, day.planned?.id ?? "", day.date)} />
          </li>
        ))}
      </ol>
      <div className="actions">
        <TurnButton isLast={center === 0} onClick={() => { scrollTo(center - 1); }}>Previous day</TurnButton>
        <TurnButton isLast={center === days.length - 1} onClick={() => { scrollTo(center + 1); }}>Next day</TurnButton>
        <Link className="button secondary" to="/week">View whole week</Link>
      </div>
      <p className="unseen" role="status">{announced}</p>
    </section>
  );
}

/** How far it is from one card to the next. */
function widthOf(list: HTMLOListElement) {
  const [first, second] = Array.from(list.children) as HTMLElement[];
  return first && second ? second.offsetLeft - first.offsetLeft : 0;
}

const nameOf = ({ date, weekday }: DaySessions, today: string) => (date === today ? `Today, ${weekday}` : weekday);

const summarize = ({ planned, done }: DaySessions) =>
  (done.length > 0 ? `Done: ${done.map(({ title }) => title).join(", ")}` : planned?.title ?? "Rest");

/** Stays a button that can have focus at the last card, so that focus isn't lost there. */
function TurnButton({ isLast, onClick, children }: { isLast: boolean; onClick: () => void; children: ReactNode }) {
  return <button className="button secondary" aria-disabled={isLast} onClick={isLast ? undefined : onClick}>{children}</button>;
}

interface DayActionsProps {
  day: DaySessions;
  today: string;
  open: WorkoutSummary | undefined;
  plan: WorkoutContent | null;
}

/** What someone can do on a day. An open workout comes first, because they can't start another one. */
function DayActions({ day: { date, done }, today, open, plan }: DayActionsProps) {
  if (date > today) {
    return done.length === 0 && <div className="actions"><Link className="button secondary" to={changeAddress(date)}>Change this day</Link></div>;
  }

  const isToday = date === today;
  const isOpen = open && (isToday || open.date === date);
  if (!isOpen && done.length === 0) {
    return (
      <div className="actions">
        {isToday && (plan ? <StartButton workout={plan} /> : <Link className="button" to="/workouts/begin">Start session</Link>)}
        <Link className={isToday ? "button secondary" : "button"} to={logAddress(date)}>Log session</Link>
      </div>
    );
  }

  return (
    <>
      {isOpen && (
        <div className="actions">
          <Link className="button" to={`/workouts/${open.id}/log`} aria-label={`Continue session: ${open.title}`}>Continue session</Link>
        </div>
      )}
      {done.map(({ id, title }) => (
        <div key={id} className="actions">
          <Link className="button" to={`/workouts/${id}`} aria-label={`View session: ${title}`}>View session</Link>
          {!isToday && <Link className="button secondary" to={`/workouts/${id}/edit`} aria-label={`Update session: ${title}`}>Update session</Link>}
        </div>
      ))}
    </>
  );
}

function StartButton({ workout }: { workout: WorkoutContent }) {
  const { page: { form, failure, onSubmit }, saving } = useBegin(() => workout);
  return (
    <form ref={form} onSubmit={onSubmit}>
      {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      <button className="button" disabled={saving}>{saving ? "Starting…" : "Start session"}</button>
    </form>
  );
}
