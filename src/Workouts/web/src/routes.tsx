import { appRoutes } from "@lifesync/shared/appRoutes";
import { DashboardPage } from "./DashboardPage";
import { AddDayPage, DeleteDayPage, EditDayPage } from "./dayPages";
import { loadDay, loadDays, loadMovements } from "./days";
import { NumbersPage } from "./NumbersPage";
import { loadDayInWeek, loadProgram } from "./program";
import { ProgramPage } from "./ProgramPage";

const app = {
  name: "LifeSync Workouts",
  description: "Plan your workout programs, log what you do and see your progress.",
};

// List each new address in src/Workouts/Program.cs too, or the server answers that it doesn't exist.
export const routes = appRoutes(app, [
  { index: true, loader: loadProgram, Component: DashboardPage },
  { path: "program", loader: loadProgram, Component: ProgramPage },
  { path: "program/:weekday", loader: loadProgram, Component: NumbersPage },
  {
    id: "movements", // Loads what the form suggests.
    loader: loadMovements,
    children: [
      { path: "days/new", loader: loadDays, Component: AddDayPage },
      { path: "days/:id/edit", loader: loadDay, Component: EditDayPage },
    ],
  },
  { path: "days/:id/delete", loader: loadDayInWeek, Component: DeleteDayPage },
]);
