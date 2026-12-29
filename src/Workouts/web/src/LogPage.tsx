import { FormPage } from "@lifesync/shared/FormPage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import type { Row } from "@lifesync/shared/rows";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useLoaderData, useNavigate } from "react-router";
import { newMovement } from "./dayDraft";
import { describeDate } from "./dates";
import { mostMovements } from "./days";
import { checkSets, countPlanned, describeSets, isTimed as isLoggedTimed, planSwap, suggestSet } from "./logging";
import { MovementField } from "./MovementField";
import { describeNumbers, draftSet, mostSets, noNumbers, type Target, type TargetDraft } from "./numbers";
import { TargetFields, TimeButton } from "./TargetFields";
import { saveWorkout, type LastTime, type loadOpenWorkout, type LoggedMovement, type SavedWorkout, type Workout } from "./workouts";

/** Logs an open workout, one set at a time. */
export function LogPage() {
  const { saved, usesKilograms, lastTimes } = useLoaderData<typeof loadOpenWorkout>();
  return saved ? <LogForm key={saved.id} opened={saved} usesKilograms={usesKilograms} lastTimes={lastTimes} /> : <NotFoundPage />;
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

/** Whether someone typed a set. Numbers that the app filled in don't count, because nobody said that they did them. */
function isTyped({ isTimed, target, start }: SetDraft) {
  const amount = isTimed ? "time" : "reps";
  const hasOtherWeight = target.weight.trim() !== start.weight.trim() && target.weight.trim() !== "";
  return target[amount].trim() === "" ? hasOtherWeight : target[amount].trim() !== start[amount].trim() || target.weight.trim() !== start.weight.trim();
}

/** Where to go on, and what to say about what was saved. */
interface Step {
  place: number;
  /** Asks for a movement: one to do instead of this one, or one more. */
  asking?: "swap" | "add" | undefined;
  news?: string;
  /** A set that was taken back. It goes back into the fields, to correct it. */
  undone?: Target | undefined;
  /** Where focus goes. It stays where it is when this is left out. */
  focus?: string;
}

/** What a button leads to: "swap" or "add", or the place of a movement. */
const stepTo = (button: string, place: number): Step => (button === "swap" || button === "add"
  ? { place, asking: button, focus: "[name^=movement]" } : { place: Number(button), focus: "h2" });

interface LogFormProps {
  opened: Workout;
  usesKilograms: boolean;
  lastTimes: LastTime[];
}

function LogForm({ opened, usesKilograms, lastTimes }: LogFormProps) {
  const [saved, setSaved] = useState(opened);
  const { title, movements } = saved.workout;
  const [place, setPlace] = useState(() => findPlace(movements));
  const movement = movements[place] ?? { name: "", plan: noNumbers, sets: [] }; // Nothing yet in an empty workout.
  const findLast = ({ name }: LoggedMovement) => lastTimes.find((last) => last.name.toLowerCase() === name.toLowerCase());
  const draftNext = (current: LoggedMovement) => {
    const last = findLast(current)?.sets;
    return draftFields(isLoggedTimed(current, last), suggestSet(current.plan, current.sets, last));
  };
  const [next, setNext] = useState(() => draftNext(movement));
  const { isTimed, target } = next;
  const typed = isTyped(next);
  const [asked, setAsking] = useState<Step["asking"]>();
  const asking = movements.length === 0 ? "add" : asked;
  const [picked, setPicked] = useState(newMovement);
  const [message, setMessage] = useState("");
  const navigate = useNavigate();

  const withSets = (sets: Target[]) =>
    ({ ...saved.workout, movements: movements.map((other, index) => (index === place ? { ...other, sets } : other)) });

  /** Adds the movement that was picked after this one. It only takes the place of one that has no sets yet. */
  const checkPicked = () => {
    const name = picked.name.trim();
    if (name === "") {
      return { errors: { [`movement-${picked.key}`]: "Enter a movement." } };
    }

    const isSwap = asking === "swap";
    const replaced = isSwap && movement.sets.length === 0 ? 1 : 0;
    const index = Math.min(place + 1 - replaced, movements.length);
    const added = { name, plan: isSwap ? planSwap(movement) : noNumbers, sets: [] };
    return { content: {
      workout: { ...saved.workout, movements: movements.toSpliced(index, replaced, added) },
      step: { place: index, news: isSwap ? `${movement.name} is swapped for ${name}.` : `${name} is added.`, focus: "h2" },
    } };
  };

  const { page, errors, saving, changeAndFocus } = useForm<{ workout: Workout["workout"]; step: Step }>({
    thing: "workout",
    check: (button) => {
      if (button === "pick") {
        return checkPicked();
      }

      if (button === "undo") {
        return { content: {
          workout: withSets(movement.sets.slice(0, -1)),
          step: { place, undone: movement.sets.at(-1), news: `Set ${String(movement.sets.length)} was removed.`, focus: ".log input" },
        } };
      }

      const isFinished = button === "finish";
      if (isFinished && !typed) {
        return { content: { workout: { ...saved.workout, isFinished }, step: { place } } };
      }

      const checked = checkSets([{ key: "next", name: "", sets: "", isTimed, isPerSet: true, targets: [target] }]);
      return "errors" in checked ? checked : { content: {
        workout: { ...withSets([...movement.sets, ...checked.content.flat()]), isFinished },
        step: isFinished || button === "done" ? { place, news: `Set ${number} is saved.` }
          : { ...stepTo(button, place), news: `Set ${number} of ${movement.name} is saved.` },
      } };
    },
    send: ({ workout }) => saveWorkout(saved, workout),
    onSaved: async (answer, { workout, step }) => {
      if (workout.isFinished) {
        await navigate(`/workouts/${saved.id}`, { replace: true });
      } else {
        setSaved({ ...(answer as SavedWorkout), workout });
        go(step, workout.movements);
      }
    },
  });

  const go = ({ place: to, asking: ask, news = "", undone, focus }: Step, list = movements) => {
    const update = () => {
      setPlace(to);
      setAsking(ask);
      setPicked(newMovement());
      setMessage(news);
      setNext(undone ? draftFields(undone.seconds !== null, undone) : draftNext(list[to] ?? movement));
    };
    if (focus) {
      changeAndFocus(update, focus);
    } else {
      update();
    }
  };

  /** What a button needs to lead somewhere else. It first saves a set that was typed, so that it isn't lost. */
  const leadsTo = (button: string) => (typed ? { value: button } : { type: "button" as const, onClick: () => { go(stepTo(button, place)); } });

  // Errors of fields that are gone, for example after Cancel, don't count.
  const hasErrors = page.failure !== "" || Object.keys(errors).some((field) => field.endsWith(asking ? picked.key : target.key));
  const number = String(movement.sets.length + 1);
  const deleteLink = <Link to={`/workouts/${saved.id}/delete`}>Delete workout</Link>;
  if (asking) {
    const isSwap = asking === "swap";
    return (
      <FormPage heading={title} {...page} hasErrors={hasErrors}>
        <p role="status" className="unseen">{message}</p>
        <MovementField
          movement={picked}
          label={isSwap ? `Movement instead of ${movement.name}` : "Movement to add"}
          hint={isSwap && movement.sets.length > 0 ? `The sets of ${movement.name} that you did stay.` : undefined}
          errors={errors}
          onChange={(name) => { setPicked({ ...picked, name }); }}
        />
        <div className="actions">
          <button className="button" value="pick">{saving ? "Saving…" : isSwap ? "Swap movement" : "Add movement"}</button>
          {movements.length > 0 ? <button type="button" className="button secondary" onClick={() => { go({ place, focus: "h2" }); }}>Cancel</button> : deleteLink}
        </div>
      </FormPage>
    );
  }

  const planned = countPlanned(movement.plan);
  const isPlanDone = planned !== null && isDone(movement);
  const plan = describeNumbers(movement.plan, usesKilograms);
  const last = findLast(movement);
  const hasRoom = movements.length < mostMovements;
  return (
    <FormPage heading={title} {...page} hasErrors={hasErrors}>
      <h2 tabIndex={-1}>{movement.name}</h2>
      {plan && <p>Planned: {plan}</p>}
      {last && <p>Last time, {describeDate(last.date, "medium")}: {describeSets(last.sets, usesKilograms)}</p>}
      {movement.sets.length > 0 && <p>Done: {describeSets(movement.sets, usesKilograms)}</p>}
      {isPlanDone && <p>You've done every set you planned.</p>}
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
        {place < movements.length - 1 && <button className="button secondary" {...leadsTo(String(place + 1))}>Next movement</button>}
        {movement.sets.length > 0 && <button className="button secondary" value="undo">Undo last set</button>}
        {movement.sets.length === 0 && <TimeButton name={movement.name} isTimed={isTimed} onChange={(timed) => { setNext({ ...next, isTimed: timed }); }} />}
        {hasRoom && !isPlanDone && <button className="button secondary" {...leadsTo("swap")}>Swap movement</button>}
        {hasRoom && <button className="button secondary" {...leadsTo("add")}>Add a movement</button>}
      </div>
      <h2>All movements</h2>
      <ol className="places">
        {movements.map(({ name, plan: goal, sets }, index) => {
          const count = countPlanned(goal);
          return (
            <li key={index}>
              <button className="button secondary" aria-current={index === place ? "step" : undefined} {...leadsTo(String(index))}>
                {name}: {String(sets.length)}{count !== null && ` of ${String(count)}`} {(count ?? sets.length) === 1 ? "set" : "sets"}
              </button>
            </li>
          );
        })}
      </ol>
      <div className="actions">
        <button className="button" value="finish">Finish workout</button>
        {deleteLink}
      </div>
    </FormPage>
  );
}
