import { useToday } from "@lifesync/shared/dates";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { Week } from "@lifesync/shared/Week";
import { Link, useLoaderData } from "react-router";
import { MovementList } from "./DayTemplates";
import { describeWeek } from "./program";
import { changeAddress, findSessions, isBefore, logAddress } from "./sessions";
import type { loadStart } from "./workouts";

/** This week of the current program, as a calendar. */
export function CalendarPage() {
  const { program, workouts } = useLoaderData<typeof loadStart>();
  const today = useToday();
  if (program.weeks.length === 0) {
    return <NotFoundPage />;
  }

  return (
    <Page heading="This week">
      <p>{describeWeek(program, today)}</p>
      <Week today={today}>
        {(day, weekday) => {
          const { date, planned, isChanged, movements, done, open } = findSessions(program, workouts, day, today);
          return (
            <>
              {done.length === 0 && <p className="summary">{planned?.title ?? (isBefore(program, date, today) ? "Before this program" : "Rest")}</p>}
              {done.length === 0 && isChanged && <p>Changed for this day</p>}
              {done.length === 0 && movements.length > 0 && <MovementList names={movements} />}
              {done.map(({ id, title }) => <p key={id} className="summary">Done: <Link to={`/workouts/${id}`}>{title}</Link></p>)}
              {open && <Link to={`/workouts/${open.id}/log`} aria-label={`Continue session: ${open.title}`}>Continue session</Link>}
              {planned && !open && done.length === 0 && date <= today && <Link to={logAddress(date)} aria-label={`Log session of ${weekday}`}>Log session</Link>}
              {date > today && done.length === 0 && <Link to={changeAddress(date)} aria-label={`Change this day: ${weekday}`}>Change this day</Link>}
            </>
          );
        }}
      </Week>
      <div className="actions"><Link className="button secondary" to="/">Back to today</Link></div>
    </Page>
  );
}
