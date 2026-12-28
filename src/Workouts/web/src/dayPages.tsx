import { DeletePage } from "@lifesync/shared/DeletePage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { useLoaderData } from "react-router";
import { draftOf, draftVariant, newDraft } from "./dayDraft";
import { DayForm } from "./DayForm";
import { deleteDay, type Day } from "./days";

/** Starts empty, or as a copy of the day that was chosen for a variant. */
export function AddDayPage() {
  const original = useLoaderData<Day | null | undefined>();
  if (original === null) {
    return <NotFoundPage />;
  }

  return original
    ? <DayForm key={original.id} heading={`Create a variant of ${original.title}`} start={() => draftVariant(original)} />
    : <DayForm key="new" heading="Create a day template" start={newDraft} />;
}

export function EditDayPage() {
  const day = useLoaderData<Day | null>();
  return day ? <DayForm key={day.id} heading={`Edit ${day.title}`} start={() => draftOf(day)} saved={day} /> : <NotFoundPage />;
}

export function DeleteDayPage() {
  const day = useLoaderData<Day | null>();
  return day ? <DeletePage thing="day template" title={day.title} send={() => deleteDay(day.id)} next="/" back="/" /> : <NotFoundPage />;
}
