import { useToday } from "@lifesync/shared/dates";
import { FormPage } from "@lifesync/shared/FormPage";
import { newId } from "@lifesync/shared/ids";
import { Page } from "@lifesync/shared/Page";
import { useForm } from "@lifesync/shared/useForm";
import { Link, useLoaderData, useNavigate } from "react-router";
import { MovementList } from "./DayTemplates";
import { addWorkout, emptyWorkout, planWorkout, type loadStart, type SavedWorkout, type WorkoutContent } from "./workouts";

/** Begins the workout that goes with the pressed button, and opens it. */
export function useBegin(choose: (button: string) => WorkoutContent) {
  const navigate = useNavigate();
  return useForm({
    thing: "workout",
    check: (button) => ({ content: choose(button) }),
    send: (workout) => addWorkout(newId(), workout),
    onSaved: (answer) => navigate(`/workouts/${(answer as SavedWorkout).id}/log`),
  });
}

/** Begins any day template, whatever the program says for today, or a workout without any plan. */
export function BeginPage() {
  const { program, workouts } = useLoaderData<typeof loadStart>();
  const today = useToday();
  const { page, saving } = useBegin((id) => planWorkout(program, id, today) ?? emptyWorkout(today));
  const heading = "Begin a workout";
  const open = workouts.find(({ isFinished }) => !isFinished);
  if (open) {
    return (
      <Page heading={heading}>
        <p>You still have an open workout. Finish or delete it before you begin another one.</p>
        <div className="actions"><Link className="button" to={`/workouts/${open.id}/log`}>Continue {open.title}</Link></div>
      </Page>
    );
  }

  return (
    <FormPage heading={heading} {...page}>
      <p>Your program stays as it is.</p>
      <ul className="cards">
        {program.days.map(({ id, title, movements }) => (
          <li key={id}>
            <h2>{title}</h2>
            <MovementList names={movements} />
            <button className="button" value={id} aria-label={`Begin ${title}`} disabled={saving}>Begin</button>
          </li>
        ))}
        <li>
          <h2>Empty workout</h2>
          <p>Add each movement when you get to it.</p>
          <button className="button" aria-label="Begin an empty workout" disabled={saving}>Begin</button>
        </li>
      </ul>
      <div className="actions"><Link to="/">Cancel</Link></div>
    </FormPage>
  );
}
