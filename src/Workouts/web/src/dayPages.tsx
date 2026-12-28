import { DeletePage } from "@lifesync/shared/DeletePage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { useLoaderData } from "react-router";
import { DayForm } from "./DayForm";
import { deleteDay, type Day } from "./days";

export function AddDayPage() {
  const days = useLoaderData<Day[]>(); // Always there, because this page is only shown to people who are signed in.
  return <DayForm heading="Create a day template" others={days} />;
}

export function EditDayPage() {
  const day = useLoaderData<Day | null>();
  return day ? <DayForm key={day.id} heading={`Edit ${day.title}`} saved={day} /> : <NotFoundPage />;
}

export function DeleteDayPage() {
  const day = useLoaderData<Day | null>();
  return day ? <DeletePage thing="day template" title={day.title} send={() => deleteDay(day.id)} next="/" back="/" /> : <NotFoundPage />;
}
