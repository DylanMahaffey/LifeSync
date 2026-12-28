import { FormPage } from "@lifesync/shared/FormPage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import type { Row } from "@lifesync/shared/rows";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useLoaderData, useNavigate } from "react-router";
import { checkSets, countPlanned, describeSets, isTimed as isLoggedTimed, suggestSet } from "./logging";
import { describeNumbers, draftSet, mostSets, type Target, type TargetDraft } from "./numbers";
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

/** The fields for a set, and what they started with. */
interface SetDraft {
  isTimed: boolean;
  target: Row<TargetDraft>;
  start: TargetDraft;
}

function draftFields(isTimed: boolean, set: Target): SetDraft {
  const target = draftSet(set);
  return { isTimed, target, start: target };
}

const draftNext = (movement: LoggedMovement) => draftFields(isLoggedTimed(movement), suggestSet(movement.plan, movement.sets));

/** Whether someone typed a set. Numbers that the app filled in don't count, because nobody said that they did them. */
function isTyped({ isTimed, target, start }: SetDraft) {
  const amount = isTimed ? "time" : "reps";
  const hasOtherWeight = target.weight.trim() !== start.weight.trim() && target.weight.trim() !== "";
  return target[amount].trim() === "" ? hasOtherWeight : target[amount].trim() !== start[amount].trim() || target.weight.trim() !== start.weight.trim();
}

function LogForm({ opened, usesKilograms }: { opened: Workout; usesKilograms: boolean }) {
  const [saved, setSaved] = useState(opened);
  const { title, movements } = saved.workout;
  const [place, setPlace] = useState(() => findPlace(movements));
  const movement = movements[place] as LoggedMovement;
  const [next, setNext] = useState(() => draftNext(movement));
  const { isTimed, target } = next;
  const typed = isTyped(next);
  const [message, setMessage] = useState("");
  const navigate = useNavigate();

  const withSets = (sets: LoggedMovement["sets"]) =>
    ({ ...saved.workout, movements: movements.map((other, index) => (index === place ? { ...other, sets } : other)) });

  const { page, errors, saving, changeAndFocus } = useForm({
    thing: "workout",
    check: (button) => {
      if (button === "undo") {
        return { content: { workout: withSets(movement.sets.slice(0, -1)), goingTo: place } };
      }

      const isFinished = button === "finish";
      if (isFinished && !typed) {
        return { content: { workout: { ...saved.workout, isFinished }, goingTo: place } };
      }

      const checked = checkSets([{ key: "next", name: "", sets: "", isTimed, isPerSet: true, targets: [target] }]);
      return "errors" in checked ? checked : { content: {
        workout: { ...withSets([...movement.sets, ...checked.content.flat()]), isFinished },
        goingTo: isFinished || button === "done" ? place : Number(button),
      } };
    },
    send: ({ workout }) => saveWorkout(saved, workout),
    onSaved: async (answer, { workout, goingTo }) => {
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
          setNext(draftFields(undone.seconds !== null, undone));
        }, ".log input");
      } else if (goingTo !== place) {
        goTo(goingTo, `Set ${String(changed.sets.length)} of ${movement.name} is saved.`);
      } else {
        setMessage(`Set ${String(changed.sets.length)} is saved.`);
        setNext(draftNext(changed));
      }
    },
  });

  const goTo = (index: number, news = "") => {
    changeAndFocus(() => {
      setPlace(index);
      setNext(draftNext(movements[index] as LoggedMovement));
      setMessage(news);
    }, "h2");
  };

  /** What a button needs to go to a movement. It first saves a set that was typed, so that it isn't lost. */
  const leadsTo = (index: number) => (typed ? { value: index } : { type: "button" as const, onClick: () => { goTo(index); } });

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
            <TargetFields target={target} isTimed={isTimed} usesKilograms={usesKilograms} errors={errors} onChange={(changes) => { setNext({ ...next, target: { ...target, ...changes } }); }} />
          </div>
          <button className="button" value="done">{saving ? "Saving…" : `Set ${number} done`}</button>
        </div>
      )}
      <div className="moves">
        {place < movements.length - 1 && <button className="button secondary" {...leadsTo(place + 1)}>Next movement</button>}
        {movement.sets.length > 0 && <button className="button secondary" value="undo">Undo last set</button>}
        {movement.sets.length === 0 && <TimeButton name={movement.name} isTimed={isTimed} onChange={(timed) => { setNext({ ...next, isTimed: timed }); }} />}
      </div>
      <h2>All movements</h2>
      <ol className="places">
        {movements.map(({ name, plan: goal, sets }, index) => {
          const count = countPlanned(goal);
          return (
            <li key={index}>
              <button className="button secondary" aria-current={index === place ? "step" : undefined} {...leadsTo(index)}>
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
