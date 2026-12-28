import { Page } from "@lifesync/shared/Page";
import { useForm } from "@lifesync/shared/useForm";
import { Link, useLoaderData, useNavigate } from "react-router";
import { MovementList } from "./DayTemplates";
import { describeNumbers } from "./numbers";
import { useToday, weekdays } from "./program";
import { addWorkout, planWorkout, writeDate, type loadStart, type SavedWorkout, type WorkoutContent } from "./workouts";

/** This week, with today's movements and their numbers. A week of only rest days counts as having no program yet. */
export function DashboardPage() {
  const { program, workouts } = useLoaderData<typeof loadStart>();
  const { days, week, numbers, usesKilograms } = program;
  const today = useToday();
  const date = writeDate(new Date());
  const planned = week.map((id) => days.find((day) => day.id === id));
  const hasProgram = planned.some(Boolean);
  const open = workouts.find(({ isFinished }) => !isFinished);
  const done = workouts.filter((workout) => workout.isFinished && workout.date === date);
  const workout = planWorkout(program, today, date);

  /** Such as "Dips: 3 sets of 8". Only the name when nothing was filled in for it. */
  const describe = (name: string, index: number) => {
    const target = numbers[today]?.[index];
    return [name, target && describeNumbers(target, usesKilograms)].filter(Boolean).join(": ");
  };

  return (
    <Page heading="Your workouts">
      {open ? <div className="begin"><Link className="button" to={`/workouts/${open.id}/log`}>Continue {open.title}</Link></div>
        : workout && done.length === 0 && <BeginButton workout={workout} />}
      {hasProgram ? (
        <ol className="cards week">
          {planned.map((day, index) => {
            const isToday = index === today;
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
        {hasProgram && <Link className="button secondary" to="/workouts/new">Log a finished workout</Link>}
        <Link className={hasProgram ? "button secondary" : "button"} to="/program">{hasProgram ? "Change your program" : "Create a program"}</Link>
        {workouts.length > 0 && <Link to="/workouts">Past workouts</Link>}
      </div>
    </Page>
  );
}

function BeginButton({ workout }: { workout: WorkoutContent }) {
  const navigate = useNavigate();
  const { page: { form, failure, onSubmit }, saving } = useForm({
    thing: "workout",
    check: () => ({ content: workout }),
    send: addWorkout,
    onSaved: (answer) => navigate(`/workouts/${(answer as SavedWorkout).id}/log`),
  });
  return (
    <form ref={form} className="begin" onSubmit={onSubmit}>
      {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      <button className="button" disabled={saving}>{saving ? "Starting…" : "Begin workout"}</button>
    </form>
  );
}
