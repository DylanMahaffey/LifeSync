import { describeTime, mondayOf, useToday } from "@lifesync/shared/dates";
import { Page } from "@lifesync/shared/Page";
import { Week } from "@lifesync/shared/Week";
import { Link, useLoaderData } from "react-router";
import { canPlan, nextMonday, type Meal } from "./meals";
import { recipeAddress } from "./recipes";

interface MealsPageProps {
  /** Whether this is next week, and not this week. */
  isNext?: boolean;
}

/** What someone plans to eat in a week, with links to add and change meals. */
export function MealsPage({ isNext = false }: MealsPageProps) {
  const meals = useLoaderData<Meal[] | null>() ?? [];
  const today = useToday();
  return (
    <Page heading={isNext ? "Next week's meals" : "This week's meals"}>
      <nav className="actions" aria-label="Weeks">
        {isNext ? <Link className="button secondary" to="/meals">This week</Link>
          : <Link className="button secondary" to="/meals/next">Next week</Link>}
      </nav>
      <Week today={today} monday={isNext ? nextMonday(today) : mondayOf(today)}>
        {(date, weekday) => (
          <>
            {meals.filter((meal) => meal.date === date).map((meal) => <PlannedMeal key={meal.id} meal={meal} weekday={weekday} />)}
            {canPlan(date, today) && <p className="add-meal"><Link to={`/meals/${date}/new`} aria-label={`Add a meal on ${weekday}`}>Add a meal</Link></p>}
          </>
        )}
      </Week>
      <div className="actions"><Link to="/">Back to your recipes</Link></div>
    </Page>
  );
}

function PlannedMeal({ meal: { id, time, name, recipe }, weekday }: { meal: Meal; weekday: string }) {
  return (
    <div className="meal">
      <p className="summary">{time !== null && `${describeTime(time)}: `}{recipe ? <Link to={recipeAddress(recipe)}>{name}</Link> : name}</p>
      <Link to={`/meals/${id}/edit`} aria-label={`Change ${name} on ${weekday}`}>Change</Link>
    </div>
  );
}
