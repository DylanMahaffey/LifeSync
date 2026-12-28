import { Page } from "@lifesync/shared/Page";
import { useLoaderData } from "react-router";
import { DayTemplates } from "./DayTemplates";
import type { Day } from "./days";

export function DashboardPage() {
  const days = useLoaderData<Day[]>(); // Always there, because this page is only shown to people who are signed in.
  return <Page heading="Your workouts"><DayTemplates days={days} /></Page>;
}
