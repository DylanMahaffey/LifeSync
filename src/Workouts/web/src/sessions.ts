import type { Day } from "./days";
import { describeNumbers } from "./numbers";
import { findDay, findPlace, weekdays, type Program } from "./program";
import type { WorkoutSummary } from "./workouts";

/**
 * Whether a date is before the person switched to their current program. Never today, which can be before it for someone who
 * switched and then flew west.
 */
export const isBefore = ({ since }: Program, date: string, today: string) => since !== null && date < since && date < today;

/** What there is to show of one date. */
export interface DaySessions {
  date: string;
  weekday: string;
  /**
   * What the current program says for the date, and nothing for a date before the person switched to it. It has no older
   * versions, so a past date gets what it says now.
   */
  planned: Day | undefined;
  /** The planned movements, such as "Dips: 3 sets of 8". Only the name when nothing was filled in for it. */
  movements: string[];
  /** The finished workouts of the date. */
  done: WorkoutSummary[];
  /** The one that was begun on the date and isn't finished. */
  open: WorkoutSummary | undefined;
}

export function findSessions(program: Program, workouts: WorkoutSummary[], date: string, today: string): DaySessions {
  const place = findPlace(program, date);
  const day = findDay(program, place);
  const planned = isBefore(program, date, today) ? undefined : program.days.find(({ id }) => id === day?.dayId);
  return {
    date,
    weekday: weekdays[place % 7] ?? "",
    planned,
    movements: planned?.movements.map((name, index) => {
      const target = day?.numbers[index];
      return [name, target && describeNumbers(target, program.usesKilograms)].filter(Boolean).join(": ");
    }) ?? [],
    done: workouts.filter((workout) => workout.isFinished && workout.date === date),
    open: workouts.find((workout) => !workout.isFinished && workout.date === date),
  };
}

/** The page to log a finished workout on, with this date filled in. */
export const logAddress = (date: string) => `/workouts/new?date=${date}`;
