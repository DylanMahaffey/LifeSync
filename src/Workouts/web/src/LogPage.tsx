import { FormPage } from "@lifesync/shared/FormPage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useLoaderData, useNavigate } from "react-router";
import { checkSets, countPlanned, describeSets, isTimed as isLoggedTimed, suggestSet } from "./logging";
import { describeNumbers, draftSet, mostSets } from "./numbers";
import { TargetFields, TimeButton } from "./TargetFields";
import { saveWorkout, type loadWorkout, type LoggedMovement, type SavedWorkout, type Workout } from "./workouts";

/** Logs an open workout, one set at a time. */
export function LogPage() {
  const { saved, usesKilograms } = useLoaderData<typeof loadWorkout>();
  return saved ? <LogForm key={saved.id} opened={saved} usesKilograms={usesKilograms} /> : <NotFoundPage />;
}

const isDone = ({ plan, sets }: LoggedMovement) => sets.length >= (countPlanned(plan) ?? mostSets);

/** Where someone goes on: at the last movement they did, or the one after it when that is done. */
function findPlace(movements: LoggedMovement[]) {
  const last = movements.findLastIndex(({ sets }) => sets.length > 0);
  const movement = movements[last];
  return movement && !(isDone(movement) && last < movements.length - 1) ? last : last + 1;
}

/** The fields for the next set. */
const draftNext = (movement: LoggedMovement) =>
  ({ isTimed: isLoggedTimed(movement), target: draftSet(suggestSet(movement.plan, movement.sets)) });

function LogForm({ opened, usesKilograms }: { opened: Workout; usesKilograms: boolean }) {
  const [saved, setSaved] = useState(opened);
  const { title, movements } = saved.workout;
  const [place, setPlace] = useState(() => findPlace(movements));
  const movement = movements[place] as LoggedMovement;
  const [{ isTimed, target }, setNext] = useState(() => draftNext(movement));
  const [message, setMessage] = useState("");
  const navigate = useNavigate();

  const withSets = (sets: LoggedMovement["sets"]) =>
    ({ ...saved.workout, movements: movements.map((other, index) => (index === place ? { ...other, sets } : other)) });

  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "workout",
    check: (button) => {
      if (button === "finish") {
        return { content: { ...saved.workout, isFinished: true } };
      }

      if (button === "undo") {
        return { content: withSets(movement.sets.slice(0, -1)) };
      }

      const checked = checkSets([{ key: "next", name: "", sets: "", isTimed, isPerSet: true, targets: [target] }]);
      return "errors" in checked ? checked : { content: withSets([...movement.sets, ...checked.content.flat()]) };
    },
    send: (workout) => saveWorkout(saved, workout),
    onSaved: async (answer, workout) => {
      if (workout.isFinished) {
        await navigate(`/workouts/${saved.id}`, { replace: true });
        return;
      }

      const changed = workout.movements[place] as LoggedMovement;
      const undone = movement.sets[changed.sets.length];
      setSaved({ ...(answer as SavedWorkout), workout });
      if (undone) { // It goes back into the fields, to correct it.
        changeAndFocus(() => {
          setMessage(`Set ${String(movement.sets.length)} was removed.`);
          setNext({ isTimed: undone.seconds !== null, target: draftSet(undone) });
        }, ".log input");
      } else {
        setMessage(`Set ${String(changed.sets.length)} is saved.`);
        setNext(draftNext(changed));
      }
    },
  });

  const goTo = (index: number) => {
    changeAndFocus(() => {
      setPlace(index);
      setNext(draftNext(movements[index] as LoggedMovement));
      setMessage("");
    }, "h2");
  };

  const planned = countPlanned(movement.plan);
  const plan = describeNumbers(movement.plan, usesKilograms);
  const number = String(movement.sets.length + 1);
  return (
    <FormPage heading={title} {...page}>
      <h2 tabIndex={-1}>{movement.name}</h2>
      {plan && <p>Planned: {plan}</p>}
      {movement.sets.length > 0 && <p>Done: {describeSets(movement.sets, usesKilograms)}</p>}
      {planned !== null && isDone(movement) && <p>You've done every set you planned.</p>}
      <p role="status" className="unseen">{message}</p>
      {movement.sets.length < mostSets && (
        <div className="numbers log">
          <div className="row">
            <TargetFields target={target} isTimed={isTimed} usesKilograms={usesKilograms} errors={errors} onChange={(changes) => { setNext({ isTimed, target: { ...target, ...changes } }); }} />
          </div>
          <button className="button" value="done">{saving ? "Saving…" : `Set ${number} done`}</button>
        </div>
      )}
      <div className="moves">
        {place < movements.length - 1 && <button type="button" className="button secondary" onClick={() => { goTo(place + 1); }}>Next movement</button>}
        {movement.sets.length > 0 && <button className="button secondary" value="undo">Undo last set</button>}
        {movement.sets.length === 0 && <TimeButton name={movement.name} isTimed={isTimed} onChange={(timed) => { setNext({ isTimed: timed, target }); }} />}
      </div>
      <h2>All movements</h2>
      <ol className="places">
        {movements.map(({ name, plan: goal, sets }, index) => {
          const count = countPlanned(goal);
          return (
            <li key={index}>
              <button type="button" className="button secondary" aria-current={index === place ? "step" : undefined} onClick={() => { goTo(index); }}>
                {name}: {String(sets.length)}{count !== null && ` of ${String(count)}`} {(count ?? sets.length) === 1 ? "set" : "sets"}
              </button>
            </li>
          );
        })}
      </ol>
      <div className="actions">
        <button className="button" value="finish">Finish workout</button>
        <Link to={`/workouts/${saved.id}/delete`}>Delete workout</Link>
      </div>
    </FormPage>
  );
}
