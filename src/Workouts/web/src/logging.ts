import { newRow } from "@lifesync/shared/rows";
import type { Errors } from "@lifesync/shared/useForm";
import { checkNumbers, describeNumbers, draftSet, type MovementDraft, type Numbers, type Target } from "./numbers";
import type { LoggedMovement } from "./workouts";

const nothing: Target = { reps: null, repsTo: null, seconds: null, weight: null, inKilograms: false };

/** How many sets were planned. Null when the plan doesn't say. */
export const countPlanned = ({ sets, targets }: Numbers) => (targets.length > 1 ? targets.length : sets);

/** What to fill in for the next set: its own plan, or else the same as the last one. A range starts at its lowest number. */
export function suggestSet(plan: Numbers, done: Target[]): Target {
  const planned = plan.targets.length > 1 ? plan.targets[done.length] : done.at(-1) ?? plan.targets[0];
  return { ...(planned ?? done.at(-1) ?? nothing), repsTo: null };
}

/** Every set of the plan, as if it went as planned. */
function planSets(plan: Numbers) {
  const sets: Target[] = [];
  while (sets.length < (countPlanned(plan) ?? 1)) {
    sets.push(suggestSet(plan, sets));
  }

  return sets;
}

/** Whether the plan says exactly what to do, so that nobody has to fill it in when it went as planned. */
const isExact = (plan: Numbers) => countPlanned(plan) !== null && plan.targets.length > 0
  && plan.targets.every(({ reps, repsTo, seconds }) => (reps ?? seconds) !== null && repsTo === null);

/** The sets of a movement as they are being typed. */
export type LogDraft = MovementDraft & {
  plan: Numbers;
  /** Whether the fields show, and not only what they say. */
  isOpen: boolean;
};

/** Whether the sets are counted in time. The plan says so when there are none yet. */
export const isTimed = ({ plan, sets }: LoggedMovement) => (sets.length > 0 ? sets : plan.targets).some(({ seconds }) => seconds !== null);

/** Opens a movement to change what was logged. */
export const draftLogged = (movement: LoggedMovement): LogDraft => ({
  ...newRow({ name: movement.name, sets: "" }),
  isTimed: isTimed(movement),
  isPerSet: true,
  targets: movement.sets.map(draftSet),
  plan: movement.plan,
  isOpen: false,
});

/** Fills in a movement as planned. Its fields only show when the plan leaves something open. */
export const draftPlanned = (movement: LoggedMovement): LogDraft =>
  ({ ...draftLogged({ ...movement, sets: planSets(movement.plan) }), isOpen: !isExact(movement.plan) });

/** Returns the sets that were done for each movement, or what is wrong with them. Each needs its reps or its time. */
export function checkSets(movements: MovementDraft[]): { content: Target[][] } | { errors: Errors } {
  const checked = checkNumbers(movements);
  const missing = movements.flatMap(({ isTimed: timed, targets }) => targets
    .filter(({ reps, time }) => (timed ? time : reps).trim() === "")
    .map(({ key }) => (timed ? [`time-${key}`, "Enter how long you did it."] : [`reps-${key}`, "Enter how many reps you did."])));
  const errors: Errors = { ...("errors" in checked && checked.errors), ...Object.fromEntries(missing) as Errors };
  return Object.keys(errors).length > 0 || "errors" in checked ? { errors } : { content: checked.content.map(({ targets }) => targets) };
}

/** Such as "3 sets of 8 at 135 lb", or "8 reps at 135 lb, 7 reps at 135 lb" when they weren't all the same. */
export function describeSets(sets: Target[], usesKilograms: boolean) {
  const [first] = sets;
  if (!first) {
    return "Not done";
  }

  const isSame = sets.every((set) => JSON.stringify(set) === JSON.stringify(first));
  return describeNumbers({ sets: sets.length, targets: isSame ? [first] : sets }, usesKilograms);
}
