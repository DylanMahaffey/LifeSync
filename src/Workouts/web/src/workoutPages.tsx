import { DeletePage } from "@lifesync/shared/DeletePage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { Link, useLoaderData } from "react-router";
import { MovementList } from "./DayTemplates";
import { describeSets, draftLogged, draftPlanned } from "./logging";
import { weekdays, type Program } from "./program";
import { WorkoutForm } from "./WorkoutForm";
import { addWorkout, deleteWorkout, describeDate, planWorkout, saveWorkout, writeDate, type loadWorkout, type WorkoutSummary } from "./workouts";

/** Logs a workout that was done without the app. It starts with today, or else the last day that had a workout. */
export function AddWorkoutPage() {
  const program = useLoaderData<Program>();
  const lastWeek = weekdays.map((_, daysAgo) => {
    const now = new Date();
    return new Date(now.getFullYear(), now.getMonth(), now.getDate() - daysAgo, 12);
  });
  const latest = lastWeek.find((day) => program.week[(day.getDay() + 6) % 7]) ?? new Date();
  const week = weekdays.map((_, weekday) => {
    const planned = planWorkout(program, weekday, "");
    return planned && { title: planned.title, movements: planned.movements.map(draftPlanned) };
  });
  return <WorkoutForm heading="Log a finished workout" startDate={writeDate(latest)} week={week} usesKilograms={program.usesKilograms} cancel="/" send={addWorkout} />;
}

export function EditWorkoutPage() {
  const { saved, usesKilograms } = useLoaderData<typeof loadWorkout>();
  if (!saved?.workout.isFinished) {
    return <NotFoundPage />;
  }

  const { title, date, movements } = saved.workout;
  return (
    <WorkoutForm
      key={saved.id}
      heading={`Change ${title}`}
      startDate={date}
      week={[{ title, movements: movements.map(draftLogged) }]}
      usesKilograms={usesKilograms}
      cancel={`/workouts/${saved.id}`}
      send={(workout) => saveWorkout(saved, workout)}
    />
  );
}

/** What was done in one workout. */
export function WorkoutPage() {
  const { saved, usesKilograms } = useLoaderData<typeof loadWorkout>();
  if (!saved) {
    return <NotFoundPage />;
  }

  const { id, workout: { title, date, isFinished, movements } } = saved;
  return (
    <Page heading={title}>
      <p>{describeDate(date)}</p>
      <MovementList names={movements.map(({ name, sets }) => `${name}: ${describeSets(sets, usesKilograms)}`)} />
      <div className="actions">
        {isFinished ? <Link className="button secondary" to={`/workouts/${id}/edit`}>Change workout</Link> : <Link className="button" to={`/workouts/${id}/log`}>Continue workout</Link>}
        <Link to={`/workouts/${id}/delete`}>Delete workout</Link>
        <Link to="/workouts">Past workouts</Link>
      </div>
    </Page>
  );
}

export function DeleteWorkoutPage() {
  const { saved } = useLoaderData<typeof loadWorkout>();
  return saved ? (
    <DeletePage thing="workout" title={saved.workout.title} send={() => deleteWorkout(saved.id)} next="/" back={`/workouts/${saved.id}`}>
      <p>You did it on {describeDate(saved.workout.date)}. Your program stays as it is.</p>
    </DeletePage>
  ) : <NotFoundPage />;
}

/** Every workout, with the newest day first. */
export function WorkoutsPage() {
  const workouts = useLoaderData<WorkoutSummary[]>();
  return (
    <Page heading="Past workouts">
      {workouts.length === 0 ? <p>You haven't logged any workouts yet.</p> : (
        <ul className="cards">
          {workouts.map(({ id, title, date, isFinished }) => (
            <li key={id}>
              <h2><Link to={`/workouts/${id}`}>{title}</Link></h2>
              <p>{describeDate(date)}{!isFinished && ", not finished yet"}</p>
            </li>
          ))}
        </ul>
      )}
    </Page>
  );
}
