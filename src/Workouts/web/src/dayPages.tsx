import { DeletePage } from "@lifesync/shared/DeletePage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { useLoaderData } from "react-router";
import { DayForm } from "./DayForm";
import { deleteDay, type Day } from "./days";
import { useProgramAddress, type loadDayInProgram } from "./program";

export function AddDayPage() {
  const days = useLoaderData<Day[]>(); // Always there, because this page is only shown to people who are signed in.
  return <DayForm heading="Create a day template" others={days} />;
}

export function EditDayPage() {
  const day = useLoaderData<Day | null>();
  return day ? <DayForm key={day.id} heading={`Edit ${day.title}`} saved={day} /> : <NotFoundPage />;
}

export function DeleteDayPage() {
  const { day, usedOn } = useLoaderData<typeof loadDayInProgram>();
  const program = useProgramAddress();
  return day ? (
    <DeletePage thing="day template" title={day.title} send={() => deleteDay(day.id)} next={program} back={program}>
      {usedOn.length > 0 && <p>It is in your program on {new Intl.ListFormat("en").format(usedOn)}. {usedOn.length === 1 ? "That becomes a rest day." : "Those become rest days."}</p>}
      <p>Any sets, reps and weights that you set for it are deleted too.</p>
    </DeletePage>
  ) : <NotFoundPage />;
}
