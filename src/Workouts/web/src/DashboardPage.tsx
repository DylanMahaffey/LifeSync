import { Page } from "@lifesync/shared/Page";
import { useState } from "react";
import { Link, useLoaderData } from "react-router";
import { useBegin } from "./BeginPage";
import { useToday } from "./dates";
import { MovementList } from "./DayTemplates";
import { GoalCard } from "./goalPages";
import { describeNumbers } from "./numbers";
import { findDay, findPlace, weekAddress, weekdays, weekOf } from "./program";
import { SuggestionPopup } from "./SuggestionPopup";
import { WeightCard } from "./WeightCard";
import { planWorkout, type loadDashboard, type WorkoutContent } from "./workouts";

/** This week, with today's movements and their numbers. A program of only rest days still has to be filled in. */
export function DashboardPage() {
  const { program, workouts, suggestions, goalState, weightState } = useLoaderData<typeof loadDashboard>();
  const { name: programName, days, weeks, usesKilograms } = program;
  const [hasErrors, setHasErrors] = useState(false);
  const date = useToday();
  const place = findPlace(program, date);
  const today = findDay(program, place);
  const week = weeks[weekOf(place)];
  const planned = week?.days.map(({ dayId }) => days.find(({ id }) => id === dayId)) ?? [];
  const programAddress = week ? weekAddress(week.id) : "/program";
  const hasWorkouts = weeks.some(({ days: each }) => each.some(({ dayId }) => dayId !== ""));
  const open = workouts.find(({ isFinished }) => !isFinished);
  const done = workouts.filter((workout) => workout.isFinished && workout.date === date);
  const workout = done.length === 0 ? planWorkout(program, today?.dayId ?? "", date) : null;

  /** Such as "Dips: 3 sets of 8". Only the name when nothing was filled in for it. */
  const describe = (name: string, index: number) => {
    const target = today?.numbers[index];
    return [name, target && describeNumbers(target, usesKilograms)].filter(Boolean).join(": ");
  };

  return (
    <Page heading="Your workouts" hasErrors={hasErrors}>
      {suggestions?.isNew && <SuggestionPopup programName={programName} suggestions={suggestions} />}
      {open ? <div className="begin"><Link className="button" to={`/workouts/${open.id}/log`}>Continue {open.title}</Link></div>
        : workout && <BeginButton workout={workout} />}
      {goalState && <GoalCard state={goalState} />}
      {weightState?.isTracked && <WeightCard state={weightState} onErrors={setHasErrors} />}
      {hasWorkouts && <p>{programName}{weeks.length > 1 && `: week ${String(weekOf(place) + 1)} of ${String(weeks.length)}`}</p>}
      {hasWorkouts ? (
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
      ) : <p>{programName} has no workouts yet. It says what you do on each day of the week.</p>}
      <div className="actions">
        {!hasWorkouts && <Link className="button" to={programAddress}>Set up your program</Link>}
        {!open && <Link className="button secondary" to="/workouts/begin">{workout ? "Begin a different workout" : "Begin a workout"}</Link>}
        <Link className="button secondary" to="/workouts/new">Log a finished workout</Link>
        {hasWorkouts && <Link className="button secondary" to={programAddress}>Change your program</Link>}
        {goalState?.isHidden && !goalState.goal && <Link to="/goal/edit">Set a goal</Link>}
        {weightState && !weightState.isTracked && <Link to="/weight">Track your weight</Link>}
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
