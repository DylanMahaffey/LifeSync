import { useToday } from "@lifesync/shared/dates";
import { Link } from "react-router";
import { weekToPlan, type Meal } from "./meals";

/** On the start page: asks for a plan for this week or next week, when there is none yet. */
export function PlanCard({ meals }: { meals: Meal[] }) {
  const week = weekToPlan(meals, useToday());
  return week && (
    <section className="ask" aria-labelledby="plan-meals">
      <h2 id="plan-meals">{week === "this" ? "Plan the rest of your week" : "Plan next week's meals"}</h2>
      <p>{week === "this" ? "You have no meals planned for this week yet." : "This week is nearly over, and next week has no meals yet."}</p>
      <div className="actions">
        {week === "this" ? <Link className="button" to="/meals">Plan this week</Link>
          : <Link className="button" to="/meals/next">Plan next week</Link>}
      </div>
    </section>
  );
}
