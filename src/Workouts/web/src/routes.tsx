import { appRoutes } from "@lifesync/shared/appRoutes";
import { BeginPage } from "./BeginPage";
import { DashboardPage } from "./DashboardPage";
import { AddDayPage, DeleteDayPage, EditDayPage } from "./dayPages";
import { loadDay, loadDays, loadMovements } from "./days";
import { LogPage } from "./LogPage";
import { NumbersPage } from "./NumbersPage";
import { loadDayInProgram, loadProgram } from "./program";
import { DeleteWeekPage, ProgramPage } from "./ProgramPage";
import { AddWorkoutPage, DeleteWorkoutPage, EditWorkoutPage, WorkoutPage, WorkoutsPage } from "./workoutPages";
import { loadOpenWorkout, loadStart, loadWorkout, loadWorkouts } from "./workouts";

const app = {
  name: "LifeSync Workouts",
  description: "Plan your workout programs, log what you do and see your progress.",
};

// List each new address in src/Workouts/Program.cs too, or the server answers that it doesn't exist.
export const routes = appRoutes(app, [
  { index: true, loader: loadStart, Component: DashboardPage },
  { path: "program", loader: loadProgram, Component: ProgramPage },
  { path: "program/:week", loader: loadProgram, Component: ProgramPage },
  { path: "program/:week/delete", loader: loadProgram, Component: DeleteWeekPage },
  { path: "program/:week/:weekday", loader: loadProgram, Component: NumbersPage },
  {
    id: "movements", // Loads what the forms suggest.
    loader: loadMovements,
    children: [
      { path: "days/new", loader: loadDays, Component: AddDayPage },
      { path: "days/:id/edit", loader: loadDay, Component: EditDayPage },
      { path: "workouts/new", loader: loadProgram, Component: AddWorkoutPage },
      { path: "workouts/:id/log", loader: loadOpenWorkout, Component: LogPage },
      { path: "workouts/:id/edit", loader: loadWorkout, Component: EditWorkoutPage },
    ],
  },
  { path: "days/:id/delete", loader: loadDayInProgram, Component: DeleteDayPage },
  { path: "workouts", loader: loadWorkouts, Component: WorkoutsPage },
  { path: "workouts/begin", loader: loadStart, Component: BeginPage },
  { path: "workouts/:id", loader: loadWorkout, Component: WorkoutPage },
  { path: "workouts/:id/delete", loader: loadWorkout, Component: DeleteWorkoutPage },
]);
