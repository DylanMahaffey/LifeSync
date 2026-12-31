import { newRow } from "@lifesync/shared/rows";
import type { Errors } from "@lifesync/shared/useForm";
import { checkNumbers, describeNumbers, draftSet, noNumbers, type MovementDraft, type Numbers, type Target } from "./numbers";
import type { LoggedMovement } from "./workouts";

const nothing: Target = { reps: null, repsTo: null, seconds: null, weight: null, inKilograms: false };

/** How many sets were planned. Null when the plan doesn't say. */
export const countPlanned = ({ sets, targets }: Numbers) => (targets.length > 1 ? targets.length : sets);

/**
 * What to fill in for the next set: its own plan, or else the same as the last one. A range starts at its lowest number.
 * What the plan leaves out comes from the first set of the last time, if that is given.
 */
export function suggestSet(plan: Numbers, done: Target[], lastTime: Target[] = []): Target {
  const planned = plan.targets.length > 1 ? plan.targets[done.length] : done.at(-1) ?? plan.targets[0];
  const before = done.at(-1) ?? lastTime[0];
  const suggested = { ...(planned ?? before ?? nothing), repsTo: null };
  return before && plan.targets.every(({ weight }) => weight === null)
    ? { ...suggested, weight: before.weight, inKilograms: before.inKilograms } : suggested;
}

/** What to do in the next set, such as "Set 2 of 3: aim for 8-12 reps at 135 lb". Only says what the plan does. */
export function describeNext(plan: Numbers, done: number, usesKilograms: boolean) {
  if (describeNumbers(plan, usesKilograms) === "") {
    return "No sets or reps planned";
  }

  const planned = countPlanned(plan);
  const number = String(done + 1);
  if (planned !== null && done >= planned) {
    return `Extra set, set ${number}`;
  }

  const target = plan.targets.length > 1 ? plan.targets[done] : plan.targets[0];
  const goal = target ? describeNumbers({ sets: null, targets: [target] }, usesKilograms) : "";
  return `Set ${number}${planned === null ? "" : ` of ${String(planned)}`}${goal && `: aim for ${goal}`}`;
}

/** The plan for a movement that is done instead: the sets that are left. Without weights, because those differ. */
export function planSwap({ plan, sets }: LoggedMovement): Numbers {
  const count = countPlanned(plan);
  const left = plan.targets.length > 1 ? plan.targets.slice(sets.length) : plan.targets;
  return { sets: count && Math.max(count - sets.length, 1), targets: left.map((target) => ({ ...target, weight: null })) };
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
  /** Whether it was added here, and wasn't planned. */
  isNew: boolean;
  /** What it was before it was swapped. */
  before: LogDraft | null;
};

/** Whether the sets are counted in time. The plan says so when there are none yet, or else the last time. */
export const isTimed = ({ plan, sets }: LoggedMovement, lastTime: Target[] = []) =>
  ([sets, plan.targets, lastTime].find(({ length }) => length > 0) ?? []).some(({ seconds }) => seconds !== null);

/** Opens a movement to change what was logged. */
export const draftLogged = (movement: LoggedMovement): LogDraft => ({
  ...newRow({ name: movement.name, sets: "" }),
  isTimed: isTimed(movement),
  isPerSet: true,
  targets: movement.sets.map(draftSet),
  plan: movement.plan,
  isOpen: false,
  isNew: false,
  before: null,
});

/** Fills in a movement as planned. Its fields only show when the plan leaves something open. */
export const draftPlanned = (movement: LoggedMovement): LogDraft =>
  ({ ...draftLogged({ ...movement, sets: planSets(movement.plan) }), isOpen: !isExact(movement.plan) });

/** A movement to fill in that wasn't planned. */
export const draftNew = (): LogDraft => ({ ...draftPlanned({ name: "", plan: noNumbers, sets: [] }), isNew: true });

/** Asks which movement was done instead. The numbers stay, but planned weights were meant for the other movement. */
export function draftSwap(movement: LogDraft, keepsWeights: boolean): LogDraft {
  const plan = planSwap({ name: "", plan: movement.plan, sets: [] });
  const targets = movement.targets.length > 0 ? movement.targets : [draftSet(suggestSet(plan, []))];
  return { ...movement, name: "", plan, targets: keepsWeights ? targets : targets.map((target) => ({ ...target, weight: "" })), isOpen: true, before: movement };
}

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
