import { appRoutes } from "@lifesync/shared/appRoutes";
import { DashboardPage } from "./DashboardPage";

const app = {
  name: "LifeSync Workouts",
  description: "Plan your workout programs, log what you do and see your progress.",
};

// List each new address in src/Workouts/Program.cs too, or the server answers that it doesn't exist.
export const routes = appRoutes(app, [{ index: true, Component: DashboardPage }]);
