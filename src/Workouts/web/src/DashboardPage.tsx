import { Page } from "@lifesync/shared/Page";
import { Link, useLoaderData } from "react-router";
import { MovementList } from "./DayTemplates";
import { describeNumbers } from "./numbers";
import { useToday, weekdays, type Program } from "./program";

/** This week, with today's movements and their numbers. A week of only rest days counts as having no program yet. */
export function DashboardPage() {
  const { days, week, numbers, usesKilograms } = useLoaderData<Program>();
  const today = useToday();
  const planned = week.map((id) => days.find((day) => day.id === id));

  /** Such as "Dips: 3 sets of 8". Only the name when nothing was filled in for it. */
  const describe = (name: string, index: number) => {
    const target = numbers[today]?.[index];
    return [name, target && describeNumbers(target, usesKilograms)].filter(Boolean).join(": ");
  };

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
                  {isToday && day && <MovementList names={day.movements.map(describe)} />}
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
