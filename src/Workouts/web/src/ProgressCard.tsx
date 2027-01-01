import { describeDate } from "@lifesync/shared/dates";
import { Link } from "react-router";
import { describeSet, type MovementProgress } from "./progress";

/** On the start page: the best set of the last two times. It doesn't judge them, because a lighter day can be planned. */
export function ProgressCard({ progress: { id, name, usesKilograms, times: [last, before] } }: { progress: MovementProgress }) {
  return last && (
    <section className="ask" aria-labelledby="your-progress">
      <h2 id="your-progress">Your progress: {name}</h2>
      <p>Best set on {describeDate(last.date, "medium")}: {describeSet(last, usesKilograms)}</p>
      {before && <p>The time before, on {describeDate(before.date, "medium")}: {describeSet(before, usesKilograms)}</p>}
      <div className="links">
        <Link to={`/progress/${id}`}>All times</Link>
        <Link to="/progress">All movements</Link>
      </div>
    </section>
  );
}
