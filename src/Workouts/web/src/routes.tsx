import { appRoutes } from "@lifesync/shared/appRoutes";
import { BeginPage } from "./BeginPage";
import { CalendarPage } from "./CalendarPage";
import { ChangeDayPage } from "./ChangeDayPage";
import { DashboardPage } from "./DashboardPage";
import { AddDayPage, DeleteDayPage, EditDayPage } from "./dayPages";
import { loadDay, loadDays, loadMovements } from "./days";
import { loadGoal, loadSavedGoal } from "./goal";
import { GoalForm } from "./GoalForm";
import { DeleteGoalPage, GoalPage, OwnNumbersPage } from "./goalPages";
import { LogPage } from "./LogPage";
import { MissedPage } from "./MissedPage";
import { NumbersPage } from "./NumbersPage";
import { loadProgram, openCurrentWeek } from "./program";
import { DeleteWeekPage, ProgramPage } from "./ProgramPage";
import { AddProgramPage, DeleteProgramPage, ProgramsPage, RenameProgramPage } from "./programPages";
import { loadProgress, loadProgressList } from "./progress";
import { ProgressListPage, ProgressPage } from "./progressPages";
import { loadDayInPrograms, loadPrograms, loadSavedProgram } from "./programs";
import { loadSuggestedProgram } from "./suggestions";
import { loadWeights } from "./weight";
import { DeleteWeightPage, DeleteWeightsPage, WeightPage } from "./WeightPage";
import { AddWorkoutPage, DeleteWorkoutPage, EditWorkoutPage, WorkoutPage, WorkoutsPage } from "./workoutPages";
import { loadDashboard, loadOpenWorkout, loadStart, loadWorkout, loadWorkouts } from "./workouts";

const app = {
  name: "LifeSync Workouts",
  description: "Plan your workout programs, log what you do and see your progress.",
};

// List each new address in src/Workouts/Program.cs too, or the server answers that it doesn't exist.
export const routes = appRoutes(app, [
  { index: true, loader: loadDashboard, Component: DashboardPage },
  { path: "week", loader: loadStart, Component: CalendarPage },
  { path: "week/:date", loader: loadProgram, Component: ChangeDayPage },
  { path: "program", loader: openCurrentWeek },
  { path: "program/:week", loader: loadSuggestedProgram, Component: ProgramPage },
  { path: "program/:week/delete", loader: loadProgram, Component: DeleteWeekPage },
  { path: "program/:week/:weekday", loader: loadSuggestedProgram, Component: NumbersPage },
  { path: "programs", loader: loadPrograms, Component: ProgramsPage },
  { path: "programs/new", loader: loadPrograms, Component: AddProgramPage },
  { path: "programs/:id/edit", loader: loadSavedProgram, Component: RenameProgramPage },
  { path: "programs/:id/delete", loader: loadSavedProgram, Component: DeleteProgramPage },
  {
    id: "movements", // Loads what the forms suggest.
    loader: loadMovements,
    children: [
      { path: "days/new", loader: loadDays, Component: AddDayPage },
      { path: "days/:id/edit", loader: loadDay, Component: EditDayPage },
      { path: "missed", loader: loadStart, Component: MissedPage },
      { path: "workouts/new", loader: loadProgram, Component: AddWorkoutPage },
      { path: "workouts/:id/log", loader: loadOpenWorkout, Component: LogPage },
      { path: "workouts/:id/edit", loader: loadWorkout, Component: EditWorkoutPage },
    ],
  },
  { path: "days/:id/delete", loader: loadDayInPrograms, Component: DeleteDayPage },
  { path: "workouts", loader: loadWorkouts, Component: WorkoutsPage },
  { path: "workouts/begin", loader: loadStart, Component: BeginPage },
  { path: "workouts/:id", loader: loadWorkout, Component: WorkoutPage },
  { path: "workouts/:id/delete", loader: loadWorkout, Component: DeleteWorkoutPage },
  { path: "progress", loader: loadProgressList, Component: ProgressListPage },
  { path: "progress/:id", loader: loadProgress, Component: ProgressPage },
  { path: "goal", loader: loadSavedGoal, Component: GoalPage },
  { path: "goal/edit", loader: loadGoal, Component: GoalForm },
  { path: "goal/numbers", loader: loadSavedGoal, Component: OwnNumbersPage },
  { path: "goal/delete", loader: loadSavedGoal, Component: DeleteGoalPage },
  { path: "weight", loader: loadWeights, Component: WeightPage },
  { path: "weight/delete", loader: loadWeights, Component: DeleteWeightsPage },
  { path: "weight/:date/delete", loader: loadWeights, Component: DeleteWeightPage },
]);
