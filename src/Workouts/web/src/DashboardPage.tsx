import { Page } from "@lifesync/shared/Page";
import { Link, useLoaderData } from "react-router";
import { MovementList } from "./DayTemplates";
import { useToday, weekdays, type Program } from "./program";

/** This week, with today's movements. A week of only rest days counts as having no program yet. */
export function DashboardPage() {
  const { days, week } = useLoaderData<Program>();
  const today = useToday();
  const planned = week.map((id) => days.find((day) => day.id === id));

  return (
    <Page heading="Your workouts">
      {planned.some(Boolean) ? (
        <>
          <ol className="cards week">
            {planned.map((day, index) => {
              const isToday = index === today;
              return (
                <li key={weekdays[index]} aria-current={isToday ? "date" : undefined}>
                  <h2>{isToday && "Today, "}{weekdays[index]}</h2>
                  <p>{day?.title ?? "Rest"}</p>
                  {isToday && day && <MovementList names={day.movements} />}
                </li>
              );
            })}
          </ol>
          <div className="actions"><Link className="button secondary" to="/program">Change your program</Link></div>
        </>
      ) : (
        <>
          <p>You don't have a program yet. It says what you do on each day of the week.</p>
          <div className="actions"><Link className="button" to="/program">Create a program</Link></div>
        </>
      )}
    </Page>
  );
}
