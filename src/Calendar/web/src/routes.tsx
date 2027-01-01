import { appRoutes } from "@lifesync/shared/appRoutes";
import { OtherWeekPage, ThisWeekPage } from "./WeekPage";

const app = {
  name: "LifeSync Calendar",
  description: "See your week in one place.",
};

// List each new address in src/Calendar/Program.cs too, or the server answers that it doesn't exist.
export const routes = appRoutes(app, [
  { index: true, Component: ThisWeekPage },
  { path: "weeks/:date", Component: OtherWeekPage },
]);
