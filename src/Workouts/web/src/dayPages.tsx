import { DeletePage } from "@lifesync/shared/DeletePage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { useLoaderData } from "react-router";
import { DayForm } from "./DayForm";
import { deleteDay, type Day } from "./days";
import { useProgramAddress } from "./program";
import type { loadDayInPrograms } from "./programs";

export function AddDayPage() {
  const days = useLoaderData<Day[]>(); // Always there, because this page is only shown to people who are signed in.
  return <DayForm heading="Create a day template" others={days} />;
}

export function EditDayPage() {
  const day = useLoaderData<Day | null>();
  return day ? <DayForm key={day.id} heading={`Edit ${day.title}`} saved={day} /> : <NotFoundPage />;
}

export function DeleteDayPage() {
  const { day, usedOn, usedIn, changedOn } = useLoaderData<typeof loadDayInPrograms>();
  const list = new Intl.ListFormat("en");
  const program = useProgramAddress();
  return day ? (
    <DeletePage thing="day template" title={day.title} send={() => deleteDay(day.id)} next={program} back={program}>
      {usedOn.length > 0 && <p>It is in your program on {list.format(usedOn)}. {usedOn.length === 1 ? "That becomes a rest day." : "Those become rest days."}</p>}
      {usedIn.length > 0 && <p>It also leaves rest days in {list.format(usedIn)}.</p>}
      {changedOn.length > 0 && <p>You chose it for {list.format(changedOn)}. {changedOn.length === 1 ? "That day goes" : "Those days go"} back to your program.</p>}
      <p>Any sets, reps and weights that you set for it are deleted too.</p>
    </DeletePage>
  ) : <NotFoundPage />;
}
