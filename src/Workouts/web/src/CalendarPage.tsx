import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { Link, useLoaderData } from "react-router";
import { addDays, describeDate, mondayOf, useToday } from "./dates";
import { MovementList } from "./DayTemplates";
import { describeWeek, weekdays } from "./program";
import { findSessions, isBefore, logAddress } from "./sessions";
import type { loadStart } from "./workouts";

/** This week of the current program, as a calendar. */
export function CalendarPage() {
  const { program, workouts } = useLoaderData<typeof loadStart>();
  const today = useToday();
  if (program.weeks.length === 0) {
    return <NotFoundPage />;
  }

  const monday = mondayOf(today);
  return (
    <Page heading="This week">
      <p>{describeWeek(program, today)}</p>
      <ol className="cards calendar">
        {weekdays.map((weekday, index) => {
          const { date, planned, movements, done, open } = findSessions(program, workouts, addDays(monday, index), today);
          const isToday = date === today;
          return (
            <li key={weekday} aria-current={isToday ? "date" : undefined}>
              <h2>{isToday && "Today, "}{weekday}</h2>
              <p>{describeDate(date, "medium")}</p>
              {done.length === 0 && <p className="summary">{planned?.title ?? (isBefore(program, date, today) ? "Before this program" : "Rest")}</p>}
              {done.length === 0 && movements.length > 0 && <MovementList names={movements} />}
              {done.map(({ id, title }) => <p key={id} className="summary">Done: <Link to={`/workouts/${id}`}>{title}</Link></p>)}
              {open && <Link to={`/workouts/${open.id}/log`} aria-label={`Continue session: ${open.title}`}>Continue session</Link>}
              {planned && !open && done.length === 0 && date <= today && <Link to={logAddress(date)} aria-label={`Log session of ${weekday}`}>Log session</Link>}
            </li>
          );
        })}
      </ol>
      <div className="actions"><Link className="button secondary" to="/">Back to today</Link></div>
    </Page>
  );
}
