import { Link } from "react-router";
import type { Day } from "./days";

/** Movements in the order in which they are done. */
export function MovementList({ names }: { names: string[] }) {
  return <ol>{names.map((name, index) => <li key={index}>{name}</li>)}</ol>;
}

/** The person's workout days, with what they can do with each. */
export function DayTemplates({ days }: { days: Day[] }) {
  return (
    <>
      <h2>Day templates</h2>
      <p><Link className="button" to="/days/new">Create a day template</Link></p>
      {days.length === 0 ? <p>You don't have any day templates yet. Create one for each kind of workout day, such as "Push A".</p> : (
        <ul className="cards">
          {days.map(({ id, title, movements }) => (
            <li key={id}>
              <h3>{title}</h3>
              <MovementList names={movements} />
              <div className="links">
                <Link to={`/days/${id}/edit`} aria-label={`Edit ${title}`}>Edit</Link>
                <Link to={`/days/${id}/delete`} aria-label={`Delete ${title}`}>Delete</Link>
              </div>
            </li>
          ))}
        </ul>
      )}
    </>
  );
}
