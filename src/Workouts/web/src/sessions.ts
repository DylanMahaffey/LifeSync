import { addDays, weekdays } from "@lifesync/shared/dates";
import { useLocation } from "react-router";
import type { Day } from "./days";
import { describeNumbers } from "./numbers";
import { findPlace, plannedDayId, programDayId, type Program } from "./program";
import { planWorkout, type WorkoutSummary } from "./workouts";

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
   * What the date was changed to, or else what the current program says for it. Nothing for a date before the person
   * switched to that program. It has no older versions, so a past date gets what it says now.
   */
  planned: Day | undefined;
  /** Whether that isn't what the program says. */
  isChanged: boolean;
  /** The planned movements, such as "Dips: 3 sets of 8". Only the name when nothing was filled in for it. */
  movements: string[];
  /** The finished workouts of the date. */
  done: WorkoutSummary[];
  /** The one that was begun on the date and isn't finished. */
  open: WorkoutSummary | undefined;
}

/** SessionEndpoints.cs in src/Workouts decides in the same way what is planned on a date. Change both together. */
export function findSessions(program: Program, workouts: WorkoutSummary[], date: string, today: string): DaySessions {
  const isEarlier = isBefore(program, date, today);
  const dayId = plannedDayId(program, date);
  const planned = isEarlier ? undefined : program.days.find(({ id }) => id === dayId);
  return {
    date,
    weekday: weekdays[findPlace(program, date) % 7] ?? "",
    planned,
    isChanged: !isEarlier && dayId !== programDayId(program, date),
    movements: (planned && planWorkout(program, planned.id, date))?.movements
      .map(({ name, plan }) => [name, describeNumbers(plan, program.usesKilograms)].filter(Boolean).join(": ")) ?? [],
    done: workouts.filter((workout) => workout.isFinished && workout.date === date),
    open: workouts.find((workout) => !workout.isFinished && workout.date === date),
  };
}

/** How many days the start page shows before and after today. The same as in src/Workouts/ChangedDateInput.cs. Change both together. */
export const daysAround = 7;

/** Whether a date can get another plan than the program has. False for what isn't a date. */
export const canChange = (date: string, today: string) =>
  addDays(date, 0) === date && date > today && date <= addDays(today, daysAround);

export const changeAddress = (date: string) => `/week/${date}`;

/** What to give a link to the start page, so that it starts with the card of this date. */
export const showCard = (card: string, today: string) => ({ card, today });

/** The date of the card to start with. That is today again the next day, because the browser remembers what a link gave. */
export function useFirstCard(today: string) {
  const state = useLocation().state as Partial<ReturnType<typeof showCard>> | null;
  return state?.today === today && state.card ? state.card : today;
}

/** The page to log a finished workout on, with this date filled in. */
export const logAddress = (date: string) => `/workouts/new?date=${date}`;
