import type { ReactNode } from "react";
import { addDays, describeDate, mondayOf, weekdays } from "./dates";

interface WeekProps {
  today: string;
  /** The Monday that it starts on. Without it, this is the week that today is in. */
  monday?: string;
  /** What a day shows below its date. */
  children?: (date: string, weekday: string) => ReactNode;
}

/** A week from Monday to Sunday, with a card for each day. */
export function Week({ today, monday = mondayOf(today), children }: WeekProps) {
  return (
    <ol className="cards calendar">
      {weekdays.map((weekday, index) => {
        const date = addDays(monday, index);
        const isToday = date === today;
        return (
          <li key={weekday} aria-current={isToday ? "date" : undefined}>
            <h2>{isToday && "Today, "}{weekday}</h2>
            <p>{describeDate(date, "medium")}</p>
            {children?.(date, weekday)}
          </li>
        );
      })}
    </ol>
  );
}
