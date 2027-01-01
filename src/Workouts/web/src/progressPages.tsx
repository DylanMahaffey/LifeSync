import { describeDate } from "@lifesync/shared/dates";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { Link, useLoaderData } from "react-router";
import { describeSet, type MovementProgress, type ProgressList } from "./progress";

/** Every movement that was done, with the best set of the last time. */
export function ProgressListPage() {
  const { usesKilograms, movements } = useLoaderData<ProgressList | null>() ?? { usesKilograms: false, movements: [] };
  return (
    <Page heading="Your progress">
      {movements.length === 0 ? <p>You haven't finished any workouts yet. Each movement that you log then shows up here.</p> : (
        <>
          <p>The best set of the last time that you did each movement.</p>
          <ul className="cards">
            {movements.map(({ id, name, last }) => (
              <li key={id}>
                <h2><Link to={`/progress/${id}`}>{name}</Link></h2>
                <p>{describeDate(last.date, "medium")}: {describeSet(last, usesKilograms)}</p>
              </li>
            ))}
          </ul>
        </>
      )}
    </Page>
  );
}

/** The best set of each time that one movement was done. */
export function ProgressPage() {
  const progress = useLoaderData<MovementProgress | null>();
  if (!progress) {
    return <NotFoundPage />;
  }

  const { name, usesKilograms, best, times } = progress;
  return (
    <Page heading={name}>
      <p>Your best set: {describeSet(best, usesKilograms)}, on {describeDate(best.date, "medium")}</p>
      <p>The heaviest set counts as the best one, and then the one with the most reps or the longest time.</p>
      <h2>The best set of each time</h2>
      <ul className="weights">
        {times.map((time) => (
          <li key={time.workoutId}>
            <Link to={`/workouts/${time.workoutId}`}>{describeDate(time.date, "medium")}</Link>
            <span>{describeSet(time, usesKilograms)}</span>
          </li>
        ))}
      </ul>
      <div className="actions"><Link to="/progress">All movements</Link></div>
    </Page>
  );
}
