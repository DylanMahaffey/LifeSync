import { describeDate, useToday } from "@lifesync/shared/dates";
import { FormPage } from "@lifesync/shared/FormPage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { useForm } from "@lifesync/shared/useForm";
import { Link, useLoaderData, useNavigate, useParams } from "react-router";
import { MovementList } from "./DayTemplates";
import { changeDate, plannedDayId, programDayId, type Program } from "./program";
import { canChange, showCard } from "./sessions";

/** Chooses what to do on one day that is still to come. The program stays the same. */
export function ChangeDayPage() {
  const program = useLoaderData<Program>();
  const date = useParams()["date"] ?? "";
  const today = useToday();
  return program.weeks.length > 0 && canChange(date, today)
    ? <ChangeDayForm key={date} program={program} date={date} today={today} />
    : <NotFoundPage />;
}

function ChangeDayForm({ program, date, today }: { program: Program; date: string; today: string }) {
  const navigate = useNavigate();
  const inProgram = programDayId(program, date);
  const planned = plannedDayId(program, date);
  const { page, saving } = useForm({
    thing: "day",
    check: (dayId) => ({ content: dayId }),
    send: (dayId) => changeDate(program.id, date, dayId),
    onSaved: () => navigate("/", { replace: true, state: showCard(date, today) }), // So that Back doesn't lead to the form.
  });

  return (
    <FormPage heading={`Change ${describeDate(date)}`} {...page}>
      <p>This only changes this one day. Your program stays as it is.</p>
      <ul className="cards">
        {[{ id: "", title: "Rest", movements: [] }, ...program.days].map(({ id, title, movements }) => (
          <li key={id}>
            <h2>{title}</h2>
            {id === inProgram && <p>In your program</p>}
            {movements.length > 0 && <MovementList names={movements} />}
            {id === planned ? <p className="summary">Planned for this day</p>
              : <button className="button" value={id} aria-label={`Choose ${title}`} disabled={saving}>Choose</button>}
          </li>
        ))}
      </ul>
      <div className="actions"><Link to="/" replace state={showCard(date, today)}>Cancel</Link></div>
    </FormPage>
  );
}
