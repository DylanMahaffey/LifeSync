import { addDays, useToday } from "@lifesync/shared/dates";
import { Page } from "@lifesync/shared/Page";
import { useState } from "react";
import { Link, useLoaderData } from "react-router";
import { DayCarousel } from "./DayCarousel";
import { GoalCard } from "./goalPages";
import { daysBack, findMissed } from "./missed";
import { MissedCard } from "./MissedCard";
import { describeWeek, findPlace, plannedDayId, weekAddress, weekOf } from "./program";
import { ProgressCard } from "./ProgressCard";
import { SuggestionPopup } from "./SuggestionPopup";
import { WeightCard } from "./WeightCard";
import type { loadDashboard } from "./workouts";

/** The days around today, with what to do on each. A program of only rest days still has to be filled in. */
export function DashboardPage() {
  const { program, workouts, suggestions, goalState, weightState, progress } = useLoaderData<typeof loadDashboard>();
  const { name: programName, weeks, changedDates } = program;
  const [hasWeightErrors, setHasWeightErrors] = useState(false);
  const [hasSkipErrors, setHasSkipErrors] = useState(false);
  const date = useToday();
  const week = weeks[weekOf(findPlace(program, date))];
  const programAddress = week ? weekAddress(week.id) : "/program";
  const hasWorkouts = weeks.some(({ days }) => days.some(({ dayId }) => dayId !== ""))
    || changedDates.some((changed) => changed.dayId !== "" && changed.date >= addDays(date, -daysBack)); // Also when the weeks only have rest days.
  const open = workouts.find(({ isFinished }) => !isFinished);
  const missed = findMissed(program, workouts, date);
  const isPlanned = plannedDayId(program, date) !== "";
  const isDone = workouts.some((workout) => workout.isFinished && workout.date === date);

  return (
    <Page heading="Your workouts" hasErrors={hasWeightErrors || hasSkipErrors}>
      {/* The missed sessions come first, because filling them in can change what is suggested. */}
      {suggestions?.isNew && missed.length === 0 && <SuggestionPopup programName={programName} suggestions={suggestions} />}
      {hasWorkouts ? (
        <>
          <p>{describeWeek(program, date)}</p>
          {missed.length > 0 && <MissedCard missed={missed} onErrors={setHasSkipErrors} />}
          <DayCarousel key={date} program={program} workouts={workouts} today={date} />
        </>
      ) : (
        <>
          {open && <div className="begin"><Link className="button" to={`/workouts/${open.id}/log`}>Continue {open.title}</Link></div>}
          <p>{programName} has no workouts yet. It says what you do on each day of the week.</p>
        </>
      )}
      {progress && <ProgressCard progress={progress} />}
      {goalState && <GoalCard state={goalState} />}
      {weightState?.isTracked && <WeightCard state={weightState} onErrors={setHasWeightErrors} />}
      <div className="actions">
        {!hasWorkouts && <Link className="button" to={programAddress}>Set up your program</Link>}
        {!open && (!hasWorkouts || isPlanned || isDone) && <Link className="button secondary" to="/workouts/begin">{hasWorkouts ? "Start a different session" : "Start a session"}</Link>}
        <Link className="button secondary" to="/workouts/new">Log a session</Link>
        {hasWorkouts && <Link className="button secondary" to={programAddress}>Change your program</Link>}
        {goalState?.isHidden && !goalState.goal && <Link to="/goal/edit">Set a goal</Link>}
        {weightState && !weightState.isTracked && <Link to="/weight">Track your weight</Link>}
        {workouts.length > 0 && <Link to="/workouts">Past workouts</Link>}
        {workouts.length > 0 && <Link to="/progress">Progress</Link>}
      </div>
    </Page>
  );
}
