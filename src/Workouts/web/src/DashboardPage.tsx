import { Page } from "@lifesync/shared/Page";
import { Link, useLoaderData } from "react-router";
import { useBegin } from "./BeginPage";
import { useToday } from "./dates";
import { MovementList } from "./DayTemplates";
import { describeNumbers } from "./numbers";
import { findDay, findPlace, weekAddress, weekdays, weekOf } from "./program";
import { planWorkout, type loadStart, type WorkoutContent } from "./workouts";

/** This week, with today's movements and their numbers. A program of only rest days counts as having no program yet. */
export function DashboardPage() {
  const { program, workouts } = useLoaderData<typeof loadStart>();
  const { days, weeks, usesKilograms } = program;
  const date = useToday();
  const place = findPlace(program, date);
  const today = findDay(program, place);
  const week = weeks[weekOf(place)];
  const planned = week?.days.map(({ dayId }) => days.find(({ id }) => id === dayId)) ?? [];
  const programAddress = week ? weekAddress(week.id) : "/program";
  const hasProgram = weeks.some(({ days: each }) => each.some(({ dayId }) => dayId !== ""));
  const open = workouts.find(({ isFinished }) => !isFinished);
  const done = workouts.filter((workout) => workout.isFinished && workout.date === date);
  const workout = done.length === 0 ? planWorkout(program, today?.dayId ?? "", date) : null;

  /** Such as "Dips: 3 sets of 8". Only the name when nothing was filled in for it. */
  const describe = (name: string, index: number) => {
    const target = today?.numbers[index];
    return [name, target && describeNumbers(target, usesKilograms)].filter(Boolean).join(": ");
  };

  return (
    <Page heading="Your workouts">
      {open ? <div className="begin"><Link className="button" to={`/workouts/${open.id}/log`}>Continue {open.title}</Link></div>
        : workout && <BeginButton workout={workout} />}
      {hasProgram && weeks.length > 1 && <p>Week {weekOf(place) + 1} of {weeks.length}</p>}
      {hasProgram ? (
        <ol className="cards week">
          {planned.map((day, index) => {
            const isToday = index === place % 7;
            return (
              <li key={weekdays[index]} aria-current={isToday ? "date" : undefined}>
                <h2>{isToday && "Today, "}{weekdays[index]}</h2>
                <p>{day?.title ?? "Rest"}</p>
                {isToday && day && <MovementList names={day.movements.map(describe)} />}
                {isToday && done.length > 0 && <div className="done">Done: {done.map(({ id, title }) => <Link key={id} to={`/workouts/${id}`}>{title}</Link>)}</div>}
              </li>
            );
          })}
        </ol>
      ) : <p>You don't have a program yet. It says what you do on each day of the week.</p>}
      <div className="actions">
        {!hasProgram && <Link className="button" to={programAddress}>Create a program</Link>}
        {!open && <Link className="button secondary" to="/workouts/begin">{workout ? "Begin a different workout" : "Begin a workout"}</Link>}
        <Link className="button secondary" to="/workouts/new">Log a finished workout</Link>
        {hasProgram && <Link className="button secondary" to={programAddress}>Change your program</Link>}
        {workouts.length > 0 && <Link to="/workouts">Past workouts</Link>}
      </div>
    </Page>
  );
}

function BeginButton({ workout }: { workout: WorkoutContent }) {
  const { page: { form, failure, onSubmit }, saving } = useBegin(() => workout);
  return (
    <form ref={form} className="begin" onSubmit={onSubmit}>
      {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      <button className="button" disabled={saving}>{saving ? "Starting…" : "Begin workout"}</button>
    </form>
  );
}
