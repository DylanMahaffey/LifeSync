import { DeletePage } from "@lifesync/shared/DeletePage";
import { describeDate, readToday, useToday } from "@lifesync/shared/dates";
import { useNewId } from "@lifesync/shared/ids";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { useState } from "react";
import { useLoaderData, useParams } from "react-router";
import { MealForm } from "./MealForm";
import { addMeal, canPlan, deleteMeal, editMeal, weekAddress, type Meal } from "./meals";

/** Adds a meal on the date in the address. */
export function AddMealPage() {
  const { date = "" } = useParams();
  const [today] = useState(readToday()); // Of when it opened, so that what was typed stays after midnight.
  const id = useNewId();
  return canPlan(date, today)
    ? <MealForm key={date} heading={`Add a meal for ${describeDate(date)}`} date={date} send={(meal) => addMeal(id(date), date, meal)} />
    : <NotFoundPage />;
}

export function EditMealPage() {
  const meal = useLoaderData<Meal | null>();
  return meal
    ? <MealForm key={meal.id} heading={`Change the meal for ${describeDate(meal.date)}`} date={meal.date} saved={meal} send={(changed) => editMeal(meal.id, changed)} />
    : <NotFoundPage />;
}

export function DeleteMealPage() {
  const meal = useLoaderData<Meal | null>();
  const today = useToday();
  return meal ? (
    <DeletePage thing="meal" title={meal.name} send={() => deleteMeal(meal.id)} next={weekAddress(meal.date, today)} back={`/meals/${meal.id}/edit`}>
      <p>It is planned for {describeDate(meal.date)}.{meal.recipe && " The recipe itself stays."}</p>
    </DeletePage>
  ) : <NotFoundPage />;
}
